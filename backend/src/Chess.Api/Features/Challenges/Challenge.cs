namespace Chess.Api.Features.Challenges;

public enum Color
{
    Black,
    White
}

public enum Preset
{
    Classic // 30 minutes
}

public class Challenge
{
    public string Id { get; set; } = null!;
    public string FromUserId { get; set; } = null!;
    public string FromUsername { get; set; } = null!;
    public string ToUserId { get; set; } = null!;
    public string ToUsername { get; set; } = null!;
    public Preset Preset { get; set; }
    public Color Color { get; set; }
    public DateTime ExpiresAt { get; set; }
}
