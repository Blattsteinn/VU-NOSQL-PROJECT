using Chess.Api.Features.Challenges;

namespace Chess.Api.Features.Games;

public enum GameStatus
{
    Created,
    Playing,
    Finished,
    Aborted
}

public class Game
{
    public string Id { get; set; } = null!;
    public string WhiteUserId { get; set; } = null!;
    public string WhiteUsername { get; set; } = null!;
    public string BlackUserId { get; set; } = null!;
    public string BlackUsername { get; set; } = null!;
    public Preset Preset { get; set; }
    public GameStatus Status { get; set; }
    public string Fen { get; set; } = null!;
    public long WhiteMs { get; set; }
    public long BlackMs { get; set; }
    public DateTime CreatedAt { get; set; }
}
