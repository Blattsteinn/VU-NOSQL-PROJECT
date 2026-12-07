namespace Chess.Api.Features.Openings;

public class OpeningService
{
    // the first four FEN fields: pieces, side to move, castling and en passant;
    // the move counters are left out because they differ between move orders that reach the same position
    public static string PositionKey(ChessBoard board) => string.Join(' ', board.ToFen().Split(' ').Take(4));
}
