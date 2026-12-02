using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace Chess.Api.Features.Puzzles;

public class PuzzleAttempt
{
    [BsonId, BsonRepresentation(BsonType.ObjectId)]
    public string Id { get; set; } = null!;
    public string UserId { get; set; } = null!;
    public string PuzzleId { get; set; } = null!;
    public int PuzzleRating { get; set; }
    public List<string> Themes { get; set; } = [];
    public bool Solved { get; set; }
    public int WrongMoves { get; set; }
    public long TimeMs { get; set; }
    public DateTime AttemptedAt { get; set; }
}

public enum PuzzleDifficulty
{
    Easy,
    Medium,
    Hard
}

public enum PuzzleAttemptStatus
{
    Continue,
    Solved,
    Wrong
}
