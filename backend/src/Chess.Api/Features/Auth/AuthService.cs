using Chess.Api.Common;
using Microsoft.AspNetCore.Identity;
using MongoDB.Driver;

namespace Chess.Api.Features.Auth;

public class AuthService(IMongoDatabase db, IPasswordHasher<User> hasher)
{
    private readonly IMongoCollection<User> _users = db.GetCollection<User>("users");

    public static async Task CreateIndexesAsync(IMongoDatabase db)
    {
        var users = db.GetCollection<User>("users");
        await users.Indexes.CreateManyAsync([
            new CreateIndexModel<User>(Builders<User>.IndexKeys.Ascending(u => u.UsernameNormalized),
                new CreateIndexOptions { Unique = true }),
            new CreateIndexModel<User>(Builders<User>.IndexKeys.Ascending(u => u.Email),
                new CreateIndexOptions { Unique = true }),
        ]);
    }

    public async Task<UserResponse> RegisterAsync(RegisterRequest req)
    {
        var user = new User
        {
            Username = req.Username,
            UsernameNormalized = req.Username.ToLowerInvariant(),
            Email = req.Email.ToLowerInvariant(),
            BirthYear = req.BirthYear,
            CreatedAt = DateTime.UtcNow
        };
        user.PasswordHash = hasher.HashPassword(user, req.Password);

        try
        {
            await _users.InsertOneAsync(user);
        }
        catch (MongoWriteException e) when (e.WriteError.Category == ServerErrorCategory.DuplicateKey)
        {
            throw new ApiException(409, "Username or email already taken");
        }

        return ToResponse(user);
    }

    private static UserResponse ToResponse(User u) => new(u.Id, u.Username, u.Email, u.BirthYear, u.CreatedAt);
}