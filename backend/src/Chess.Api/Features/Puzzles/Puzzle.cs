using MongoDB.Bson.Serialization.Attributes;

namespace Chess.Api.Features.Puzzles;

public class Puzzle
{
    [BsonId]
    public string Id { get; set; } = null!;
    public string Fen { get; set; } = null!;
    public List<string> Moves { get; set; } = [];
    public int Rating { get; set; }
    public List<string> Themes { get; set; } = [];
}
