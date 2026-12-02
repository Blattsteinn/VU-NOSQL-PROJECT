using System.Globalization;
using System.Text.RegularExpressions;
using Chess.Api.Features.Games;
using Chess.Api.Features.Reports;
using Chess.Api.Infrastructure;
using MongoDB.Driver;

namespace Chess.Import;

public static class GameImport
{
    private const int BatchSize = 500;
    private const string Source = "lichess_import";

    public static async Task RunAsync(IMongoDatabase db, ClickHouseClient clickHouse, string pgnPath, int count)
    {
        var games = db.GetCollection<FinishedGame>("games");

        // ClickHouse has no upsert, so a new import replaces the previous one in both databases
        await games.DeleteManyAsync(g => g.Source == Source);
        await clickHouse.ExecuteAsync($"DELETE FROM games WHERE source = '{Source}'");
        await clickHouse.ExecuteAsync($"DELETE FROM moves WHERE source = '{Source}'");

        var batch = new List<ImportedGame>();
        var imported = 0;
        var skipped = 0;

        foreach (var pgnGame in PgnReader.ReadGames(pgnPath))
        {
            var game = TryConvert(pgnGame);
            if (game is null)
            {
                skipped++;
                continue;
            }

            batch.Add(game);
            imported++;

            var batchIsFull = batch.Count == BatchSize;
            if (batchIsFull)
            {
                await WriteAsync(games, clickHouse, batch);
                batch.Clear();
                Console.WriteLine($"Imported {imported} games");
            }

            if (imported == count)
                break;
        }

        var lastBatchHasGames = batch.Count > 0;
        if (lastBatchHasGames)
            await WriteAsync(games, clickHouse, batch);

        Console.WriteLine($"Done: {imported} games imported, {skipped} skipped");
    }

    private record ImportedGame(FinishedGame Game, List<MovePlayedEvent> Moves);

    private record PlayedMove(string Uci, string San, long ClockMs);

    // returns null for games the platform can't represent: unrated, correspondence, no clocks,
    // unknown terminations, fewer than 2 moves or moves the rules library rejects
    private static ImportedGame? TryConvert(PgnGame pgn)
    {
        var h = pgn.Headers;

        var isRatedWithClock = h.GetValueOrDefault("Event", "").StartsWith("Rated ") && h.GetValueOrDefault("TimeControl", "-") != "-";
        if (!isRatedWithClock)
            return null;

        var board = new ChessBoard { AutoEndgameRules = AutoEndgameRules.InsufficientMaterial | AutoEndgameRules.Repetition };
        var moves = PlayMoves(board, pgn.MoveText);
        if (moves is null || moves.Count < 2)
            return null;

        var result = ParseResult(h["Result"]);
        var termination = ParseTermination(h.GetValueOrDefault("Termination", ""), result, board);
        if (result is null || termination is null)
            return null;

        var (baseMs, incrementMs) = ParseTimeControl(h["TimeControl"]);
        var startedAt = DateTime.ParseExact($"{h["UTCDate"]} {h["UTCTime"]}", "yyyy.MM.dd HH:mm:ss",
            CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal);

        var gameId = h["Site"].Split('/').Last();
        var moveEvents = new List<MovePlayedEvent>();
        long[] clockBeforeMoveMs = [baseMs, baseMs];
        var playedAt = startedAt;

        for (var i = 0; i < moves.Count; i++)
        {
            var side = i % 2;
            // %clk is the time left after the move, and the increment was added on top of it
            var thinkMs = Math.Max(0, clockBeforeMoveMs[side] - moves[i].ClockMs + incrementMs);
            clockBeforeMoveMs[side] = moves[i].ClockMs;
            playedAt = playedAt.AddMilliseconds(thinkMs);

            moveEvents.Add(new MovePlayedEvent(gameId, Source, i + 1, moves[i].Uci, thinkMs, playedAt));
        }

        var game = new FinishedGame
        {
            Id = gameId,
            WhiteUserId = "",
            WhiteUsername = h["White"],
            BlackUserId = "",
            BlackUsername = h["Black"],
            WhiteElo = ParseElo(h.GetValueOrDefault("WhiteElo")),
            BlackElo = ParseElo(h.GetValueOrDefault("BlackElo")),
            Preset = null,
            Category = h["Event"].Split(' ')[1].ToLowerInvariant(),
            Result = result.Value,
            Termination = termination.Value,
            Eco = h.GetValueOrDefault("ECO"),
            Opening = h.GetValueOrDefault("Opening"),
            Moves = moves.Select(m => m.Uci).ToList(),
            Pgn = pgn.Pgn,
            Fen = board.ToFen(),
            WhiteMs = clockBeforeMoveMs[0],
            BlackMs = clockBeforeMoveMs[1],
            CreatedAt = startedAt,
            FinishedAt = playedAt,
            Source = Source
        };

        return new ImportedGame(game, moveEvents);
    }

    // plays every SAN move on the board; null if a move is illegal, has no clock, or the board ended the game early
    private static List<PlayedMove>? PlayMoves(ChessBoard board, string moveText)
    {
        var moves = new List<PlayedMove>();

        foreach (Match token in MoveTextToken.Matches(moveText))
        {
            var clock = token.Groups["clock"];
            if (clock.Success)
            {
                if (moves.Count > 0)
                    moves[^1] = moves[^1] with { ClockMs = ParseClockMs(clock.Value) };
                continue;
            }

            var san = token.Groups["san"].Value.TrimEnd('?', '!');

            if (board.IsEndGame)
                return null;

            try
            {
                if (!board.Move(san))
                    return null;
            }
            catch (ChessException)
            {
                return null;
            }

            moves.Add(new PlayedMove(ToUci(board.ExecutedMoves.Last()), san, -1));
        }

        var everyMoveHasClock = moves.All(m => m.ClockMs >= 0);
        return everyMoveHasClock ? moves : null;
    }

    private static string ToUci(Move move)
    {
        var promotion = move.IsPromotion ? char.ToLowerInvariant(move.Promotion!.Type.AsChar).ToString() : "";

        return $"{move.OriginalPosition}{move.NewPosition}{promotion}";
    }

    private static GameResult? ParseResult(string result) => result switch
    {
        "1-0" => GameResult.WhiteWins,
        "0-1" => GameResult.BlackWins,
        "1/2-1/2" => GameResult.Draw,
        _ => null
    };

    // Lichess only writes "Normal" for games decided on the board, so the board says how they ended
    private static Termination? ParseTermination(string lichessTermination, GameResult? result, ChessBoard board)
    {
        switch (lichessTermination)
        {
            case "Time forfeit":
                return Termination.Timeout;
            case "Abandoned":
                return Termination.Abandoned;
            case "Normal" when board.IsEndGame:
                return board.EndGame!.EndgameType switch
                {
                    EndgameType.Checkmate => Termination.Checkmate,
                    EndgameType.Stalemate => Termination.Stalemate,
                    EndgameType.Repetition => Termination.Repetition,
                    EndgameType.InsufficientMaterial => Termination.InsufficientMaterial,
                    _ => null
                };
            case "Normal":
                return result == GameResult.Draw ? Termination.Agreement : Termination.Resignation;
            default:
                return null;
        }
    }

    // "180+2" -> 3 minutes, 2 second increment
    private static (long BaseMs, long IncrementMs) ParseTimeControl(string timeControl)
    {
        var parts = timeControl.Split('+');

        return (long.Parse(parts[0]) * 1000, long.Parse(parts[1]) * 1000);
    }

    // "0:02:57" or "0:00:09.5"
    private static long ParseClockMs(string clock) =>
        (long)TimeSpan.Parse(clock, CultureInfo.InvariantCulture).TotalMilliseconds;

    private static int? ParseElo(string? elo) => int.TryParse(elo, out var value) ? value : null;

    private static async Task WriteAsync(IMongoCollection<FinishedGame> games, ClickHouseClient clickHouse, List<ImportedGame> batch)
    {
        await games.InsertManyAsync(batch.Select(b => b.Game));

        var gameRows = batch.Select(b => ToGameFinishedEvent(b.Game)).ToList();
        var moveRows = batch.SelectMany(b => b.Moves).ToList();
        await clickHouse.InsertRowsAsync("games", gameRows);
        await clickHouse.InsertRowsAsync("moves", moveRows);
    }

    private static GameFinishedEvent ToGameFinishedEvent(FinishedGame g) => new(
        g.Id, g.Source, g.Category,
        g.WhiteUserId, g.BlackUserId, g.WhiteUsername, g.BlackUsername,
        g.WhiteElo, g.BlackElo,
        g.Result, g.Termination,
        g.Eco ?? "", g.Opening ?? "",
        g.Moves.Count, g.CreatedAt, g.FinishedAt);

    // matches a comment (capturing its clock, as in "{ [%clk 0:02:57] }") or a SAN move, which always starts with a letter;
    // move numbers ("1.", "1...") and the result ("1-0") start with a digit, so they never match
    private static readonly Regex MoveTextToken = new(@"\{(?:[^}]*?\[%clk (?<clock>[\d:.]+)\])?[^}]*\}|(?<san>[A-Za-z][^\s{}]*)", RegexOptions.Compiled);
}
