using MongoDB.Bson.Serialization.Attributes;

namespace Chess.Api.Features.Openings;

public class Opening
{
    [BsonId]
    public string Position { get; set; } = null!;
    public string Eco { get; set; } = null!;
    public string Name { get; set; } = null!;
}
