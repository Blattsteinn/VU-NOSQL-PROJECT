using MongoDB.Driver;

namespace Chess.Api.Features.Openings;

public class OpeningService
{
    // the longest Lichess opening line is 18 moves (36 plies)
    private const int MaxOpeningPlies = 40;

    private readonly IMongoCollection<Opening> _openings;
    private readonly ILogger<OpeningService> _logger;

    public OpeningService(IMongoDatabase db, ILogger<OpeningService> logger)
    {
        _openings = db.GetCollection<Opening>("openings");
        _logger = logger;
    }

    // the first four FEN fields: pieces, side to move, castling and en passant;
    // the move counters are left out because they differ between move orders that reach the same position
    public static string PositionKey(ChessBoard board) => string.Join(' ', board.ToFen().Split(' ').Take(4));

    // the named opening reached latest in the game, or null if no position matches
    public async Task<Opening?> FindAsync(List<string> uciMoves)
    {
        var keys = PositionKeysAfterEachPly(uciMoves);

        try
        {
            // db.openings.find({ _id: { $in: keys } })
            var found = await _openings.Find(o => keys.Contains(o.Position)).ToListAsync();

            return found.MaxBy(o => keys.LastIndexOf(o.Position));
        }
        catch (MongoException e)
        {
            _logger.LogWarning(e, "Opening lookup failed");
            return null;
        }
    }

    private static List<string> PositionKeysAfterEachPly(List<string> uciMoves)
    {
        var board = new ChessBoard();
        var keys = new List<string>();

        foreach (var uci in uciMoves.Take(MaxOpeningPlies))
        {
            try
            {
                if (!board.Move(new Move(uci[..2], uci[2..4])))
                    break;
            }
            catch (ChessException)
            {
                break;
            }

            keys.Add(PositionKey(board));
        }

        return keys;
    }
}
