namespace Chess.Api.Features.Games;

public static class GameRules
{
    public static ChessBoard RebuildBoard(List<string> moves)
    {
        var board = new ChessBoard { AutoEndgameRules = AutoEndgameRules.InsufficientMaterial | AutoEndgameRules.Repetition };

        foreach (var uci in moves)
            TryMove(board, uci);

        return board;
    }

    public static bool TryMove(ChessBoard board, string uci)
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

    public static string BuildPgn(Game game, List<string> moves)
    {
        var board = RebuildBoard(moves);
        var result = game.Result switch
        {
            GameResult.WhiteWins => "1-0",
            GameResult.BlackWins => "0-1",
            _ => "1/2-1/2"
        };

        board.AddHeader("Event", "Chessing classic game");
        board.AddHeader("Site", "Chessing");
        board.AddHeader("Date", game.CreatedAt.ToString("yyyy.MM.dd"));
        board.AddHeader("Round", "-");
        board.AddHeader("White", game.WhiteUsername);
        board.AddHeader("Black", game.BlackUsername);
        board.AddHeader("Result", result);
        board.AddHeader("Termination", game.Termination == Termination.Timeout ? "Time forfeit" : "Normal");

        var pgn = board.ToPgn();

        // gera.chess only writes the result after endings it detects itself (e.g. mate, stalement),
        // it does not have a resignation or a timeout ending
        var libraryWroteResult = board.IsEndGame;
        if (!libraryWroteResult)
            pgn += " " + result;

        // library marks a stalemating move with "$" (e.g. Qf7$) 
        // it's not a valid PGN
        return pgn.Replace("$", "");
    }

    public static bool IsWhiteToMove(Game game) => game.Fen.Split(' ')[1] == "w";

    public static long TimeLeftMs(Game game, bool white, DateTime now)
    {
        var thinkingMs = (long)(now - game.LastMoveAt!.Value).TotalMilliseconds;
        var clockMs = white ? game.WhiteMs : game.BlackMs;

        return clockMs - thinkingMs;
    }

    public static void EndOnTime(Game game, bool whiteRanOut)
    {
        SetClock(game, whiteRanOut, 0);
        End(game, whiteRanOut ? GameResult.BlackWins : GameResult.WhiteWins, Termination.Timeout);
    }

    public static void EndFromBoard(Game game, EndGameInfo endGame)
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

    public static void End(Game game, GameResult result, Termination termination)
    {
        game.Status = GameStatus.Finished;
        game.Result = result;
        game.Termination = termination;
    }

    public static void SetClock(Game game, bool white, long ms)
    {
        if (white)
            game.WhiteMs = ms;
        else
            game.BlackMs = ms;
    }
}
