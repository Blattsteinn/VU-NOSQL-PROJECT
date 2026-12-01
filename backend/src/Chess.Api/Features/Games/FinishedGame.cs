using Chess.Api.Features.Challenges;
using MongoDB.Bson.Serialization.Attributes;

namespace Chess.Api.Features.Games;

public class FinishedGame
{
    [BsonId]
    public string Id { get; set; } = null!;
    public string WhiteUserId { get; set; } = null!;
    public string WhiteUsername { get; set; } = null!;
    public string BlackUserId { get; set; } = null!;
    public string BlackUsername { get; set; } = null!;
    public Preset Preset { get; set; }
    public GameResult Result { get; set; }
    public Termination Termination { get; set; }
    public List<string> Moves { get; set; } = [];
    public string Pgn { get; set; } = null!;
    public string Fen { get; set; } = null!;
    public long WhiteMs { get; set; }
    public long BlackMs { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime FinishedAt { get; set; }
    public string Source { get; set; } = "platform";
}
