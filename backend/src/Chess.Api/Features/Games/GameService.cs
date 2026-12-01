using Chess.Api.Common;
using Chess.Api.Features.Challenges;
using Microsoft.AspNetCore.SignalR;
using StackExchange.Redis;

namespace Chess.Api.Features.Games;

public class GameService
{
    public const string StartFen = "rnbqkbnr/pppppppp/8/8/8/8/PPPPPPPP/RNBQKBNR w KQkq - 0 1";

    private const long ClassicMs = 30 * 60 * 1000;

    private readonly GameStore _gameStore;
    private readonly IHubContext<PlayHub> _playHub;

    public GameService(GameStore gameStore, IHubContext<PlayHub> playHub)
    {
        _gameStore = gameStore;
        _playHub = playHub;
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
        var game = await _gameStore.LoadAsync(id) ?? throw new ApiException(404, "Game not found");
        var moves = await _gameStore.LoadMovesAsync(id);

        return ToResponse(game, moves);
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
            var board = RebuildBoard(moves);

            var moverIsWhite = userId == game.WhiteUserId;
            if (board.Turn != (moverIsWhite ? PieceColor.White : PieceColor.Black))
                throw new ApiException(409, "It's not your turn");

            var now = DateTime.UtcNow;

            // clocks start running only once both players have made first move
            if (game.Status == GameStatus.Playing)
            {
                var timeLeftMs = TimeLeftMs(game, moverIsWhite, now);

                if (timeLeftMs <= 0)
                {
                    EndOnTime(game, moverIsWhite);
                    await _gameStore.SaveAfterMovingAsync(game, null, null);
                    await PushGameEndedAsync(game);

                    throw new ApiException(409, "Your time ran out");
                }

                SetClock(game, moverIsWhite, timeLeftMs);
            }

            if (!TryMove(board, uci))
                throw new ApiException(409, "Illegal move");

            var ply = moves.Count + 1;
            game.Fen = board.ToFen();
            game.LastMoveAt = now;

            if (ply == 2)
                game.Status = GameStatus.Playing;

            if (board.IsEndGame)
                EndFromBoard(game, board.EndGame!);

            long? deadlineMs = game.Status == GameStatus.Playing
                ? new DateTimeOffset(now).ToUnixTimeMilliseconds() + (moverIsWhite ? game.BlackMs : game.WhiteMs)
                : null;

            await _gameStore.SaveAfterMovingAsync(game, uci, deadlineMs);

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

    // we'll need the history to detect repetition
    private static ChessBoard RebuildBoard(List<string> moves)
    {
        var board = new ChessBoard { AutoEndgameRules = AutoEndgameRules.InsufficientMaterial | AutoEndgameRules.Repetition };

        foreach (var uci in moves)
            TryMove(board, uci);

        return board;
    }

    // plays a UCI move (e2e4, e7e8q).
    private static bool TryMove(ChessBoard board, string uci)
    {   
        // UCI move is 5 chars when  a pawn promotes
        // 5th as in piece in which we promote
        var promotion = uci.Length == 5 ? uci[4] : 'q';
        ChessPromotionResultEventHandler choosePromotion = (_, e) => e.PromotionResult = promotion switch
        {
            'r' => PromotionType.ToRook,
            'b' => PromotionType.ToBishop,
            'n' => PromotionType.ToKnight,
            _ => PromotionType.ToQueen
        };

        board.OnPromotePawn += choosePromotion;
        try
        {
            var move = new Move(uci[..2], uci[2..4]);

            return board.IsValidMove(move) && board.Move(move);
        }
        catch (ChessException)
        {
            return false;
        }
        finally
        {
            board.OnPromotePawn -= choosePromotion;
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

            var whiteToMove = IsWhiteToMove(game);
            var playerToMoveHasTimeLeft = TimeLeftMs(game, whiteToMove, DateTime.UtcNow) > 0;
            if (playerToMoveHasTimeLeft)
                return;

            EndOnTime(game, whiteToMove);
            await _gameStore.SaveAfterMovingAsync(game, null, null);
            await PushGameEndedAsync(game);
        }
        finally
        {
            await _gameStore.ReleaseLockAsync(id, lockToken);
        }
    }

    private static bool IsWhiteToMove(Game game) => game.Fen.Split(' ')[1] == "w";

    private static long TimeLeftMs(Game game, bool white, DateTime now)
    {
        var thinkingMs = (long)(now - game.LastMoveAt!.Value).TotalMilliseconds;
        var clockMs = white ? game.WhiteMs : game.BlackMs;

        return clockMs - thinkingMs;
    }

    private static void EndOnTime(Game game, bool whiteRanOut)
    {
        SetClock(game, whiteRanOut, 0);
        End(game, whiteRanOut ? GameResult.BlackWins : GameResult.WhiteWins, Termination.Timeout);
    }

    private static void EndFromBoard(Game game, EndGameInfo endGame)
    {
        switch (endGame.EndgameType)
        {
            case EndgameType.Checkmate:
                End(game, endGame.WonSide == PieceColor.White ? GameResult.WhiteWins : GameResult.BlackWins, Termination.Checkmate);
                break;
            case EndgameType.Stalemate:
                End(game, GameResult.Draw, Termination.Stalemate);
                break;
            case EndgameType.Repetition:
                End(game, GameResult.Draw, Termination.Repetition);
                break;
            case EndgameType.InsufficientMaterial:
                End(game, GameResult.Draw, Termination.InsufficientMaterial);
                break;
        }
    }

    private async Task PushGameEndedAsync(Game game)
    {
        var ended = new GameEndedDto(game.Id, game.Result!.Value, game.Termination!.Value);

        await _playHub.Clients.Users([game.WhiteUserId, game.BlackUserId]).SendAsync("GameEnded", ended);
    }

    private static void End(Game game, GameResult result, Termination termination)
    {
        game.Status = GameStatus.Finished;
        game.Result = result;
        game.Termination = termination;
    }

    private static void SetClock(Game game, bool white, long ms)
    {
        if (white)
            game.WhiteMs = ms;
        else
            game.BlackMs = ms;
    }

    public static GameDto ToResponse(Game g, List<string> moves) =>
        new(g.Id, g.WhiteUsername, g.BlackUsername, g.Preset, g.Status, g.Fen, g.WhiteMs, g.BlackMs, moves,
            g.CreatedAt, g.LastMoveAt, g.Result, g.Termination);
}
