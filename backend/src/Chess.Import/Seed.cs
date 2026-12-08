using Chess.Api.Features.Auth;
using Chess.Api.Features.Challenges;
using Chess.Api.Features.Games;
using Chess.Api.Features.Openings;
using Chess.Api.Features.Puzzles;
using Chess.Api.Features.Reports;
using Chess.Api.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging.Abstractions;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Chess.Import;

public static class Seed
{
    public const string Password = "password";

    private const long ClassicMs = 30 * 60 * 1000;

    private record SeedUser(string Username, string Role, int BirthYear);

    private static readonly SeedUser[] Users =
    [
        new("alice", "admin", 1998),
        new("bob", "user", 2001),
        new("carol", "user", 1995),
        new("dave", "user", 2003)
    ];

    private record Script(string Name, string[] Moves, GameResult Result, Termination Termination);

    private static readonly Script ScholarsMate = new("Scholar's mate",
        ["e2e4", "e7e5", "f1c4", "b8c6", "d1h5", "g8f6", "h5f7"],
        GameResult.WhiteWins, Termination.Checkmate);

    private static readonly Script FoolsMate = new("Fool's mate",
        ["f2f3", "e7e5", "g2g4", "d8h4"],
        GameResult.BlackWins, Termination.Checkmate);

    private static readonly Script LegalsMate = new("Légal's mate",
        ["e2e4", "e7e5", "g1f3", "d7d6", "f1c4", "c8g4", "b1c3", "g7g6", "f3e5", "g4d1", "c4f7", "e8e7", "c3d5"],
        GameResult.WhiteWins, Termination.Checkmate);

    private static readonly Script MollerAttack = new("Italian, Møller attack",
        ["e2e4", "e7e5", "g1f3", "b8c6", "f1c4", "f8c5", "c2c3", "g8f6", "d2d4", "e5d4", "c3d4", "c5b4",
         "b1c3", "f6e4", "e1g1", "e4c3", "b2c3", "b4c3", "d4d5", "c3a1"],
        GameResult.BlackWins, Termination.Resignation);

    private static readonly Script RuyLopez = new("Ruy Lopez",
        ["e2e4", "e7e5", "g1f3", "b8c6", "f1b5", "a7a6", "b5a4", "g8f6", "e1g1", "f8e7", "f1e1", "b7b5",
         "a4b3", "d7d6", "c2c3", "e8g8", "h2h3", "c6a5", "b3c2", "c7c5", "d2d4", "d8c7"],
        GameResult.WhiteWins, Termination.Resignation);

    private static readonly Script QueensGambit = new("Queen's Gambit Declined",
        ["d2d4", "d7d5", "c2c4", "e7e6", "b1c3", "g8f6", "c1g5", "f8e7", "e2e3", "e8g8", "g1f3", "b8d7"],
        GameResult.Draw, Termination.Agreement);

    private static readonly Script Najdorf = new("Sicilian Najdorf",
        ["e2e4", "c7c5", "g1f3", "d7d6", "d2d4", "c5d4", "f3d4", "g8f6", "b1c3", "a7a6"],
        GameResult.BlackWins, Termination.Timeout);

    private static readonly Script KnightShuffle = new("Knight shuffle",
        ["g1f3", "g8f6", "f3g1", "f6g8", "g1f3", "g8f6", "f3g1", "f6g8"],
        GameResult.Draw, Termination.Repetition);

    private record SeedGame(string White, string Black, Script Script, int DaysAgo);

    private static readonly SeedGame[] Games =
    [
        new("alice", "bob", ScholarsMate, 13),
        new("bob", "alice", MollerAttack, 12),
        new("carol", "dave", RuyLopez, 12),
        new("dave", "carol", FoolsMate, 11),
        new("alice", "carol", QueensGambit, 10),
        new("bob", "dave", Najdorf, 9),
        new("carol", "alice", LegalsMate, 8),
        new("dave", "bob", KnightShuffle, 7),
        new("alice", "dave", RuyLopez, 6),
        new("bob", "carol", ScholarsMate, 5),
        new("carol", "bob", QueensGambit, 4),
        new("dave", "alice", MollerAttack, 3),
        new("alice", "bob", Najdorf, 2),
        new("bob", "alice", LegalsMate, 1),
        new("carol", "dave", KnightShuffle, 1),
        new("alice", "carol", FoolsMate, 0)
    ];

    public static async Task RunAsync(IMongoDatabase db, ClickHouseClient clickHouse)
    {
        var users = db.GetCollection<User>("users");
        var games = db.GetCollection<FinishedGame>("games");
        var attempts = db.GetCollection<PuzzleAttempt>("puzzle_attempts");

        await DeletePreviousSeedAsync(users, games, attempts, clickHouse);

        var created = Users.Select(CreateUser).ToDictionary(u => u.Username);
        await users.InsertManyAsync(created.Values);

        var today = DateTime.UtcNow.Date;
        var seeded = Games.Select((g, i) => BuildGame(g, created[g.White], created[g.Black], today, i)).ToList();

        var openingService = new OpeningService(db, NullLogger<OpeningService>.Instance);
        foreach (var game in seeded.Select(s => s.Game))
        {
            var opening = await openingService.FindAsync(game.Moves);
            game.Eco = opening?.Eco;
            game.Opening = opening?.Name;
        }

        await games.InsertManyAsync(seeded.Select(s => s.Game));
        await clickHouse.InsertRowsAsync("games", seeded.Select(s => ToGameFinishedEvent(s.Game)).ToList());
        await clickHouse.InsertRowsAsync("moves", seeded.SelectMany(s => s.Moves).ToList());

        var gamesWithOpening = seeded.Count(s => s.Game.Opening is not null);
        Console.WriteLine($"Done: {created.Count} users and {seeded.Count} games, {gamesWithOpening} with an opening");
        Console.WriteLine($"Log in as {string.Join(", ", Users.Select(u => u.Username))} with the password \"{Password}\" (alice is an admin)");
    }

    private static async Task DeletePreviousSeedAsync(IMongoCollection<User> users, IMongoCollection<FinishedGame> games,
        IMongoCollection<PuzzleAttempt> attempts, ClickHouseClient clickHouse)
    {
        var usernames = Users.Select(u => u.Username).ToList();
        var oldUserIds = await users.Find(u => usernames.Contains(u.UsernameNormalized)).Project(u => u.Id).ToListAsync();
        if (oldUserIds.Count == 0)
            return;

        var oldGameIds = await games
            .Find(g => oldUserIds.Contains(g.WhiteUserId) || oldUserIds.Contains(g.BlackUserId))
            .Project(g => g.Id)
            .ToListAsync();

        await games.DeleteManyAsync(g => oldGameIds.Contains(g.Id));
        await attempts.DeleteManyAsync(a => oldUserIds.Contains(a.UserId));
        await users.DeleteManyAsync(u => oldUserIds.Contains(u.Id));

        var userIdList = string.Join(", ", oldUserIds.Select(id => $"'{id}'"));
        await clickHouse.ExecuteAsync($"DELETE FROM puzzle_attempts WHERE user_id IN ({userIdList})");
        if (oldGameIds.Count > 0)
        {
            var gameIdList = string.Join(", ", oldGameIds.Select(id => $"'{id}'"));
            await clickHouse.ExecuteAsync($"DELETE FROM games WHERE game_id IN ({gameIdList})");
            await clickHouse.ExecuteAsync($"DELETE FROM moves WHERE game_id IN ({gameIdList})");
        }

        Console.WriteLine($"Deleted the previous seed: {oldUserIds.Count} users, {oldGameIds.Count} games and their puzzle attempts");
    }

    private static User CreateUser(SeedUser seed)
    {
        var user = new User
        {
            Id = ObjectId.GenerateNewId().ToString(),
            Username = seed.Username,
            UsernameNormalized = seed.Username.ToLowerInvariant(),
            Email = $"{seed.Username}@example.com",
            BirthYear = seed.BirthYear,
            Role = seed.Role,
            CreatedAt = DateTime.UtcNow.Date.AddDays(-30)
        };
        user.PasswordHash = new PasswordHasher<User>().HashPassword(user, Password);

        return user;
    }

    private record SeededGame(FinishedGame Game, List<MovePlayedEvent> Moves);

    private static SeededGame BuildGame(SeedGame seed, User white, User black, DateTime today, int index)
    {
        var script = seed.Script;
        var board = new ChessBoard { AutoEndgameRules = AutoEndgameRules.InsufficientMaterial | AutoEndgameRules.Repetition };
        foreach (var uci in script.Moves)
        {
            if (board.IsEndGame || !GameRules.TryMove(board, uci))
                throw new InvalidOperationException($"{script.Name}: {uci} can't be played");
        }

        var game = new Game
        {
            Id = Guid.NewGuid().ToString("N"),
            WhiteUserId = white.Id,
            WhiteUsername = white.Username,
            BlackUserId = black.Id,
            BlackUsername = black.Username,
            Preset = Preset.Classic,
            Fen = board.ToFen(),
            CreatedAt = today.AddDays(-seed.DaysAgo).AddHours(17 + index % 5),
            Status = GameStatus.Finished,
            Result = script.Result,
            Termination = script.Termination
        };
        CheckEnding(script, board);

        var random = new Random(index);
        long[] clockMs = [ClassicMs, ClassicMs];
        var playedAt = game.CreatedAt;
        var moveEvents = new List<MovePlayedEvent>();

        for (var i = 0; i < script.Moves.Length; i++)
        {
            var thinkMs = random.NextInt64(2_000, 40_000);
            clockMs[i % 2] -= thinkMs;
            playedAt = playedAt.AddMilliseconds(thinkMs);
            moveEvents.Add(new MovePlayedEvent(game.Id, "platform", i + 1, script.Moves[i], thinkMs, playedAt));
        }

        var finishedAt = playedAt;
        if (script.Termination == Termination.Timeout)
        {
            var sideToMove = script.Moves.Length % 2;
            finishedAt = playedAt.AddMilliseconds(clockMs[sideToMove]);
            clockMs[sideToMove] = 0;
        }

        game.WhiteMs = clockMs[0];
        game.BlackMs = clockMs[1];

        var moves = script.Moves.ToList();
        var finished = new FinishedGame
        {
            Id = game.Id,
            WhiteUserId = game.WhiteUserId,
            WhiteUsername = game.WhiteUsername,
            BlackUserId = game.BlackUserId,
            BlackUsername = game.BlackUsername,
            Preset = game.Preset,
            Result = script.Result,
            Termination = script.Termination,
            Moves = moves,
            Pgn = GameRules.BuildPgn(game, moves),
            Fen = game.Fen,
            WhiteMs = game.WhiteMs,
            BlackMs = game.BlackMs,
            CreatedAt = game.CreatedAt,
            FinishedAt = finishedAt
        };

        return new SeededGame(finished, moveEvents);
    }

    private static void CheckEnding(Script script, ChessBoard board)
    {
        var expected = new Game { Result = script.Result, Termination = script.Termination };
        var actual = new Game();
        if (board.IsEndGame)
            GameRules.EndFromBoard(actual, board.EndGame!);

        var scriptEndsOnBoard = script.Termination is Termination.Checkmate or Termination.Stalemate
            or Termination.Repetition or Termination.InsufficientMaterial;
        var matches = scriptEndsOnBoard
            ? actual.Result == expected.Result && actual.Termination == expected.Termination
            : !board.IsEndGame;

        if (!matches)
            throw new InvalidOperationException(
                $"{script.Name}: expected {script.Result} by {script.Termination}, the board says {actual.Result?.ToString() ?? "still playing"} by {actual.Termination?.ToString() ?? "-"}");
    }

    private static GameFinishedEvent ToGameFinishedEvent(FinishedGame g) => new(
        g.Id, g.Source, "classical",
        g.WhiteUserId, g.BlackUserId, g.WhiteUsername, g.BlackUsername,
        WhiteElo: null, BlackElo: null,
        g.Result, g.Termination,
        g.Eco ?? "", g.Opening ?? "",
        g.Moves.Count, g.CreatedAt, g.FinishedAt);
}
