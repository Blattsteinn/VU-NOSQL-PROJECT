using System.Text.RegularExpressions;
using Chess.Api.Common;
using Chess.Api.Features.Games;
using Chess.Api.Features.Reports;
using MongoDB.Driver;

namespace Chess.Api.Features.Puzzles;

public class PuzzleService
{
    private const int EasyBelowRating = 1200;
    private const int HardAboveRating = 1800;
    private static readonly Regex UciMove = new("^[a-h][1-8][a-h][1-8][qrbn]?$");

    private readonly IMongoCollection<Puzzle> _puzzles;
    private readonly IMongoCollection<PuzzleAttempt> _attempts;
    private readonly ClickHouseEventQueue _clickHouseEventQueue;

    public PuzzleService(IMongoDatabase db, ClickHouseEventQueue clickHouseEventQueue)
    {
        _puzzles = db.GetCollection<Puzzle>("puzzles");
        _attempts = db.GetCollection<PuzzleAttempt>("puzzle_attempts");
        _clickHouseEventQueue = clickHouseEventQueue;
    }

    public static async Task CreateIndexesAsync(IMongoDatabase db)
    {
        var puzzles = db.GetCollection<Puzzle>("puzzles");
        await puzzles.Indexes.CreateManyAsync([
            new CreateIndexModel<Puzzle>(Builders<Puzzle>.IndexKeys.Ascending(p => p.Rating)),
            new CreateIndexModel<Puzzle>(Builders<Puzzle>.IndexKeys.Ascending(p => p.Themes)),
        ]);

        var attempts = db.GetCollection<PuzzleAttempt>("puzzle_attempts");
        await attempts.Indexes.CreateOneAsync(new CreateIndexModel<PuzzleAttempt>(Builders<PuzzleAttempt>.IndexKeys
            .Ascending(a => a.UserId).Descending(a => a.AttemptedAt)));
    }

    // a random puzzle of that difficulty the player hasn't solved yet; failed puzzles can come up again
    public async Task<PuzzleDto> GetNextAsync(string userId, PuzzleDifficulty difficulty)
    {
        var solvedIds = await _attempts.Distinct(a => a.PuzzleId, a => a.UserId == userId && a.Solved).ToListAsync();
        var (minRating, maxRating) = RatingRange(difficulty);

        var filter = Builders<Puzzle>.Filter.Gte(p => p.Rating, minRating)
                     & Builders<Puzzle>.Filter.Lte(p => p.Rating, maxRating)
                     & Builders<Puzzle>.Filter.Nin(p => p.Id, solvedIds);

        var puzzle = await _puzzles.Aggregate().Match(filter).Sample(1).FirstOrDefaultAsync()
                     ?? throw new ApiException(404, "You've solved every puzzle of this difficulty");

        return ToResponse(puzzle);
    }

    // how many puzzles of each difficulty the player has solved, out of all of them
    public async Task<List<PuzzleProgressDto>> GetProgressAsync(string userId)
    {
        var solvedAttempts = await _attempts.Find(a => a.UserId == userId && a.Solved).ToListAsync();
        var solvedPerDifficulty = solvedAttempts
            .DistinctBy(a => a.PuzzleId)
            .CountBy(a => DifficultyOf(a.PuzzleRating))
            .ToDictionary();

        var progress = new List<PuzzleProgressDto>();
        foreach (var difficulty in Enum.GetValues<PuzzleDifficulty>())
        {
            var (minRating, maxRating) = RatingRange(difficulty);
            var total = await _puzzles.CountDocumentsAsync(p => p.Rating >= minRating && p.Rating <= maxRating);

            progress.Add(new PuzzleProgressDto(difficulty, solvedPerDifficulty.GetValueOrDefault(difficulty), total));
        }

        return progress;
    }

    public async Task<PuzzleDto> GetAsync(string id)
    {
        var puzzle = await LoadAsync(id);

        return ToResponse(puzzle);
    }

    public async Task<List<string>> GetThemesAsync()
    {

        var themes = await _puzzles.Distinct<string>("themes", FilterDefinition<Puzzle>.Empty).ToListAsync();
        themes.Sort(StringComparer.Ordinal);

        return themes;
    }

    // the client sends every move it has played so far; the attempt is saved once it is solved or failed
    public async Task<PuzzleAttemptResultDto> AttemptAsync(string userId, string id, PuzzleAttemptRequestDto req)
    {
        var puzzle = await LoadAsync(id);

        if (req.Moves.Any(move => !UciMove.IsMatch(move)))
            throw new ApiException(400, "Moves must be in UCI notation");

        var playerMoveCount = PlayerMoveCount(puzzle);
        if (req.Moves.Count > playerMoveCount)
            throw new ApiException(400, $"This puzzle needs only {playerMoveCount} moves");

        var (status, opponentMove) = Grade(puzzle, req.Moves);

        if (status == PuzzleAttemptStatus.Continue)
            return new PuzzleAttemptResultDto(status, opponentMove, null);

        // a wrong move isn't saved: the player takes it back and tries again
        if (status == PuzzleAttemptStatus.Wrong)
            return new PuzzleAttemptResultDto(status, null, null);

        await SaveAttemptAsync(userId, puzzle, solved: true, req.WrongMoves, req.TimeMs);

        return new PuzzleAttemptResultDto(status, null, Solution(puzzle));
    }

    // giving up: the attempt is saved as not solved, so the puzzle can come up again
    public async Task<PuzzleSolutionDto> ShowSolutionAsync(string userId, string id, ShowSolutionRequestDto req)
    {
        var puzzle = await LoadAsync(id);

        await SaveAttemptAsync(userId, puzzle, solved: false, req.WrongMoves, req.TimeMs);

        return new PuzzleSolutionDto(Solution(puzzle));
    }

    public async Task<PagedResult<PuzzleAttemptDto>> GetHistoryAsync(string userId, int page, int pageSize)
    {
        if (page < 1 || pageSize is < 1 or > 100)
            throw new ApiException(400, "Page must be 1 or more and page size between 1 and 100");

        var total = await _attempts.CountDocumentsAsync(a => a.UserId == userId);
        var attempts = await _attempts.Find(a => a.UserId == userId)
            .SortByDescending(a => a.AttemptedAt)
            .Skip((page - 1) * pageSize)
            .Limit(pageSize)
            .ToListAsync();

        var items = attempts.Select(a => new PuzzleAttemptDto(
            a.PuzzleId, a.PuzzleRating, DifficultyOf(a.PuzzleRating), a.Themes, a.Solved, a.WrongMoves, a.TimeMs, a.AttemptedAt)).ToList();

        return new PagedResult<PuzzleAttemptDto>(items, page, pageSize, total);
    }

    private static (PuzzleAttemptStatus Status, string? OpponentMove) Grade(Puzzle puzzle, List<string> playerMoves)
    {
        var board = ChessBoard.LoadFromFen(puzzle.Fen, AutoEndgameRules.None);
        GameRules.TryMove(board, puzzle.Moves[0]);

        for (var i = 0; i < playerMoves.Count; i++)
        {
            var expected = puzzle.Moves[1 + 2 * i];
            var isLastPlayerMove = 2 + 2 * i >= puzzle.Moves.Count;

            if (playerMoves[i] != expected)
            {
                var givesCheckmate = GameRules.TryMove(board, playerMoves[i])
                                     && board.EndGame?.EndgameType == EndgameType.Checkmate;
                return (givesCheckmate ? PuzzleAttemptStatus.Solved : PuzzleAttemptStatus.Wrong, null);
            }

            if (isLastPlayerMove)
                return (PuzzleAttemptStatus.Solved, null);

            GameRules.TryMove(board, expected);
            GameRules.TryMove(board, puzzle.Moves[2 + 2 * i]);
        }

        var opponentReply = puzzle.Moves[2 * playerMoves.Count];
        return (PuzzleAttemptStatus.Continue, opponentReply);
    }

    private async Task SaveAttemptAsync(string userId, Puzzle puzzle, bool solved, int wrongMoves, long timeMs)
    {
        var attempt = new PuzzleAttempt
        {
            UserId = userId,
            PuzzleId = puzzle.Id,
            PuzzleRating = puzzle.Rating,
            Themes = puzzle.Themes,
            Solved = solved,
            WrongMoves = wrongMoves,
            TimeMs = timeMs,
            AttemptedAt = DateTime.UtcNow
        };

        await _attempts.InsertOneAsync(attempt);

        _clickHouseEventQueue.Add(new PuzzleAttemptedEvent(
            userId, puzzle.Id, DifficultyOf(puzzle.Rating), puzzle.Themes, solved, wrongMoves, timeMs, attempt.AttemptedAt));
    }

    private async Task<Puzzle> LoadAsync(string id) =>
        await _puzzles.Find(p => p.Id == id).FirstOrDefaultAsync()
        ?? throw new ApiException(404, "Puzzle not found");

    private static int PlayerMoveCount(Puzzle puzzle) => puzzle.Moves.Count / 2;

    private static List<string> Solution(Puzzle puzzle) => puzzle.Moves.Skip(1).ToList();

    public static PuzzleDifficulty DifficultyOf(int rating) => rating switch
    {
        < EasyBelowRating => PuzzleDifficulty.Easy,
        > HardAboveRating => PuzzleDifficulty.Hard,
        _ => PuzzleDifficulty.Medium
    };

    private static (int Min, int Max) RatingRange(PuzzleDifficulty difficulty) => difficulty switch
    {
        PuzzleDifficulty.Easy => (0, EasyBelowRating - 1),
        PuzzleDifficulty.Medium => (EasyBelowRating, HardAboveRating),
        _ => (HardAboveRating + 1, int.MaxValue)
    };

    private static PuzzleDto ToResponse(Puzzle p) =>
        new(p.Id, p.Fen, p.Moves[0], p.Rating, DifficultyOf(p.Rating), p.Themes, PlayerMoveCount(p));
}
