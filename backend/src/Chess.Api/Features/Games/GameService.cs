using Chess.Api.Common;
using Chess.Api.Features.Challenges;
using Chess.Api.Features.Openings;
using Chess.Api.Features.Reports;
using Microsoft.AspNetCore.SignalR;
using MongoDB.Driver;
using StackExchange.Redis;

namespace Chess.Api.Features.Games;

public class GameService
{
    public const string StartFen = "rnbqkbnr/pppppppp/8/8/8/8/PPPPPPPP/RNBQKBNR w KQkq - 0 1";

    private const long ClassicMs = 30 * 60 * 1000;

    private readonly GameStore _gameStore;
    private readonly IHubContext<PlayHub> _playHub;
    private readonly IMongoCollection<FinishedGame> _games;
    private readonly ClickHouseEventQueue _clickHouseEventQueue;
    private readonly OpeningService _openingService;

    public GameService(GameStore gameStore, IHubContext<PlayHub> playHub, IMongoDatabase db, ClickHouseEventQueue clickHouseEventQueue,
        OpeningService openingService)
    {
        _gameStore = gameStore;
        _playHub = playHub;
        _games = db.GetCollection<FinishedGame>("games");
        _clickHouseEventQueue = clickHouseEventQueue;
        _openingService = openingService;
    }

    public static async Task CreateIndexesAsync(IMongoDatabase db)
    {
        var games = db.GetCollection<FinishedGame>("games");
        await games.Indexes.CreateManyAsync([
            new CreateIndexModel<FinishedGame>(Builders<FinishedGame>.IndexKeys
                .Ascending(g => g.WhiteUserId).Descending(g => g.FinishedAt)),
            new CreateIndexModel<FinishedGame>(Builders<FinishedGame>.IndexKeys
                .Ascending(g => g.BlackUserId).Descending(g => g.FinishedAt)),
        ]);
    }

    // called when accepting a challenge
    public Game QueueCreateGame(ITransaction tx, string whiteUserId, string whiteUsername, string blackUserId, string blackUsername, Preset preset)
    {
        var game = new Game
        {
            Id = Guid.NewGuid().ToString("N"),
            WhiteUserId = whiteUserId,
            WhiteUsername = whiteUsername,
            BlackUserId = blackUserId,
            BlackUsername = blackUsername,
            Preset = preset,
            Status = GameStatus.Created,
            Fen = StartFen,
            WhiteMs = ClassicMs,
            BlackMs = ClassicMs,
            CreatedAt = DateTime.UtcNow
        };

        _gameStore.QueueCreate(tx, game);

        return game;
    }

    public async Task<GameDto> GetAsync(string id)
    {
        // gets from redis if game is still on
        var game = await _gameStore.LoadAsync(id);
        if (game is not null)
            return ToResponse(game, await _gameStore.LoadMovesAsync(id));

        var finished = await _games.Find(g => g.Id == id).FirstOrDefaultAsync()
                       ?? throw new ApiException(404, "Game not found");

        return ToResponse(finished);
    }

    public async Task<MoveDto> MakeMoveAsync(string userId, string id, string uci)
    {

        var lockToken = await _gameStore.TakeLockAsync(id)
                        ?? throw new ApiException(409, "The game is busy, try again");
        try
        {
            var game = await _gameStore.LoadAsync(id) ?? throw new ApiException(404, "Game not found");

            if (userId != game.WhiteUserId && userId != game.BlackUserId)
                throw new ApiException(403, "You're not playing in this game");

            if (game.Status is not (GameStatus.Created or GameStatus.Playing))
                throw new ApiException(409, "The game is over");

            var moves = await _gameStore.LoadMovesAsync(id);
            var board = GameRules.RebuildBoard(moves);

            var moverIsWhite = userId == game.WhiteUserId;
            if (board.Turn != (moverIsWhite ? PieceColor.White : PieceColor.Black))
                throw new ApiException(409, "It's not your turn");

            var now = DateTime.UtcNow;

            // clocks start running only once both players have made first move
            if (game.Status == GameStatus.Playing)
            {
                var timeLeftMs = GameRules.TimeLeftMs(game, moverIsWhite, now);

                if (timeLeftMs <= 0)
                {
                    GameRules.EndOnTime(game, moverIsWhite);
                    await SaveFinishedGameAsync(game, moves, null);
                    await PushGameEndedAsync(game);

                    throw new ApiException(409, "Your time ran out");
                }

                GameRules.SetClock(game, moverIsWhite, timeLeftMs);
            }

            if (!GameRules.TryMove(board, uci))
                throw new ApiException(409, "Illegal move");

            var ply = moves.Count + 1;
            // white's first move counts from when the game was created
            var thinkMs = (long)(now - (game.LastMoveAt ?? game.CreatedAt)).TotalMilliseconds;
            game.Fen = board.ToFen();
            game.LastMoveAt = now;

            if (ply == 2)
                game.Status = GameStatus.Playing;

            if (board.IsEndGame)
                GameRules.EndFromBoard(game, board.EndGame!);

            long? deadlineMs = game.Status == GameStatus.Playing
                ? new DateTimeOffset(now).ToUnixTimeMilliseconds() + (moverIsWhite ? game.BlackMs : game.WhiteMs)
                : null;

            if (game.Status == GameStatus.Finished)
                await SaveFinishedGameAsync(game, moves, uci);
            else
                await _gameStore.SaveAfterMovingAsync(game, uci, deadlineMs);

            _clickHouseEventQueue.Add(new MovePlayedEvent(game.Id, "platform", ply, uci, thinkMs, now));

            var san = board.ExecutedMoves.Last().San!;
            var move = new MoveDto(game.Id, uci, san, game.Fen, game.WhiteMs, game.BlackMs, ply, game.Status, game.Result, game.Termination);

            await _playHub.Clients.Users([game.WhiteUserId, game.BlackUserId]).SendAsync("MoveMade", move);
            if (game.Status == GameStatus.Finished)
                await PushGameEndedAsync(game);

            return move;
        }
        finally
        {
            await _gameStore.ReleaseLockAsync(id, lockToken);
        }
    }

    // called by GameDeadlinesWorker when the side to move's deadline has passed
    public async Task TimeOutIfDueAsync(string id)
    {
        var lockToken = await _gameStore.TakeLockAsync(id);
        if (lockToken is null)
            return;

        try
        {
            var game = await _gameStore.LoadAsync(id);

            if (game is not { Status: GameStatus.Playing })
            {
                await _gameStore.RemoveDeadlineAsync(id);
                return;
            }

            var whiteToMove = GameRules.IsWhiteToMove(game);
            var playerToMoveHasTimeLeft = GameRules.TimeLeftMs(game, whiteToMove, DateTime.UtcNow) > 0;
            if (playerToMoveHasTimeLeft)
                return;

            GameRules.EndOnTime(game, whiteToMove);
            await SaveFinishedGameAsync(game, await _gameStore.LoadMovesAsync(id), null);
            await PushGameEndedAsync(game);
        }
        finally
        {
            await _gameStore.ReleaseLockAsync(id, lockToken);
        }
    }

    public async Task<GameDto> GetCurrentAsync(string userId)
    {
        var gameId = await _gameStore.LoadCurrentGameIdAsync(userId)
                     ?? throw new ApiException(404, "You're not in a game");

        return await GetAsync(gameId);
    }

    public async Task ResignAsync(string userId, string id)
    {
        var lockToken = await _gameStore.TakeLockAsync(id)
                        ?? throw new ApiException(409, "The game is busy, try again");
        try
        {
            var game = await _gameStore.LoadAsync(id) ?? throw new ApiException(404, "Game not found");

            if (userId != game.WhiteUserId && userId != game.BlackUserId)
                throw new ApiException(403, "You're not playing in this game");

            if (game.Status == GameStatus.Created)
                throw new ApiException(409, "Before both players have moved, abort the game instead");

            if (game.Status != GameStatus.Playing)
                throw new ApiException(409, "The game is over");

            var resignerIsWhite = userId == game.WhiteUserId;
            GameRules.End(game, resignerIsWhite ? GameResult.BlackWins : GameResult.WhiteWins, Termination.Resignation);

            await SaveFinishedGameAsync(game, await _gameStore.LoadMovesAsync(id), null);
            await PushGameEndedAsync(game);
        }
        finally
        {
            await _gameStore.ReleaseLockAsync(id, lockToken);
        }
    }

    public async Task AbortAsync(string userId, string id)
    {
        var lockToken = await _gameStore.TakeLockAsync(id)
                        ?? throw new ApiException(409, "The game is busy, try again");
        try
        {
            var game = await _gameStore.LoadAsync(id) ?? throw new ApiException(404, "Game not found");

            if (userId != game.WhiteUserId && userId != game.BlackUserId)
                throw new ApiException(403, "You're not playing in this game");

            var bothPlayersHaveMoved = game.Status != GameStatus.Created;
            if (bothPlayersHaveMoved)
                throw new ApiException(409, "A game can only be aborted before both players have moved");

            await _gameStore.DeleteAsync(game);
            await _playHub.Clients.Users([game.WhiteUserId, game.BlackUserId]).SendAsync("GameAborted", new GameAbortedDto(game.Id));
        }
        finally
        {
            await _gameStore.ReleaseLockAsync(id, lockToken);
        }
    }

    private async Task SaveFinishedGameAsync(Game game, List<string> movesBefore, string? lastUci)
    {
        List<string> moves = lastUci is null ? movesBefore : [.. movesBefore, lastUci];
        var opening = await _openingService.FindAsync(moves);

        var finished = new FinishedGame
        {
            Id = game.Id,
            WhiteUserId = game.WhiteUserId,
            WhiteUsername = game.WhiteUsername,
            BlackUserId = game.BlackUserId,
            BlackUsername = game.BlackUsername,
            Preset = game.Preset,
            Result = game.Result!.Value,
            Termination = game.Termination!.Value,
            Eco = opening?.Eco,
            Opening = opening?.Name,
            Moves = moves,
            Pgn = GameRules.BuildPgn(game, moves),
            Fen = game.Fen,
            WhiteMs = game.WhiteMs,
            BlackMs = game.BlackMs,
            CreatedAt = game.CreatedAt,
            FinishedAt = DateTime.UtcNow
        };

        await _games.ReplaceOneAsync(g => g.Id == game.Id, finished, new ReplaceOptions { IsUpsert = true });
        await _gameStore.DeleteAsync(game);

        _clickHouseEventQueue.Add(new GameFinishedEvent(
            finished.Id, finished.Source, "classical",
            finished.WhiteUserId, finished.BlackUserId, finished.WhiteUsername, finished.BlackUsername,
            WhiteElo: null, BlackElo: null,
            finished.Result, finished.Termination,
            finished.Eco ?? "", finished.Opening ?? "",
            moves.Count, finished.CreatedAt, finished.FinishedAt));
    }

    private async Task PushGameEndedAsync(Game game)
    {
        var ended = new GameEndedDto(game.Id, game.Result!.Value, game.Termination!.Value);

        await _playHub.Clients.Users([game.WhiteUserId, game.BlackUserId]).SendAsync("GameEnded", ended);
    }

    private static GameDto ToResponse(FinishedGame g) =>
        new(g.Id, g.WhiteUsername, g.BlackUsername, g.Preset, GameStatus.Finished, g.Fen, g.WhiteMs, g.BlackMs, g.Moves,
            g.CreatedAt, g.FinishedAt, g.Result, g.Termination);

    public static GameDto ToResponse(Game g, List<string> moves) =>
        new(g.Id, g.WhiteUsername, g.BlackUsername, g.Preset, g.Status, g.Fen, g.WhiteMs, g.BlackMs, moves,
            g.CreatedAt, g.LastMoveAt, g.Result, g.Termination);
}
