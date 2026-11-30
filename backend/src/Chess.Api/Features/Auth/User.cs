using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace Chess.Api.Features.Auth;

public class User
{
    [BsonId, BsonRepresentation(BsonType.ObjectId)]
    public string Id { get; set; } = null!;
    public string Username { get; set; } = null!;
    public string UsernameNormalized { get; set; } = null!;
    public string Email { get; set; } = null!;
    public string PasswordHash { get; set; } = null!;
    public int BirthYear { get; set; }
    public string Role { get; set; } = "user";
    public DateTime CreatedAt { get; set; }
}