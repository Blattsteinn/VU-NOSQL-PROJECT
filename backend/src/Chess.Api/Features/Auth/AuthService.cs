using Chess.Api.Common;
using Microsoft.AspNetCore.Identity;
using MongoDB.Driver;

namespace Chess.Api.Features.Auth;

public class AuthService
{
    private readonly IMongoCollection<User> _users;
    private readonly SessionStore _sessions;
    private readonly IPasswordHasher<User> _hasher;

    public AuthService(
        IMongoDatabase db,
        SessionStore sessions,
        IPasswordHasher<User> hasher)
    {
        _users = db.GetCollection<User>("users");
        _sessions = sessions;
        _hasher = hasher;
    }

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

    public async Task<AuthSuccessDto> RegisterAsync(RegisterRequestDto req)
    {
        var user = new User
        {
            Username = req.Username,
            UsernameNormalized = req.Username.ToLowerInvariant(),
            Email = req.Email.ToLowerInvariant(),
            BirthYear = req.BirthYear,
            CreatedAt = DateTime.UtcNow
        };
        user.PasswordHash = _hasher.HashPassword(user, req.Password);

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

    public async Task<(string Token, AuthSuccessDto User)> LoginAsync(LoginRequestDto req)
    {
        var name = req.Username.ToLowerInvariant();
        var user = await _users.Find(u => u.UsernameNormalized == name).FirstOrDefaultAsync();

        if (user is null ||
            _hasher.VerifyHashedPassword(user, user.PasswordHash, req.Password) == PasswordVerificationResult.Failed)
            throw new ApiException(401, "Invalid username or password");

        var token = await _sessions.CreateAsync(user.Id);
        return (token, ToResponse(user));
    }

    public Task LogoutAsync(string token) => _sessions.DeleteAsync(token);

    public async Task<AuthSuccessDto> GetUserAsync(string userId)
    {
        var user = await _users.Find(u => u.Id == userId).FirstOrDefaultAsync()
                   ?? throw new ApiException(404, "User not found");

        return ToResponse(user);
    }

    private static AuthSuccessDto ToResponse(User u) => new(u.Id, u.Username, u.Email, u.BirthYear, u.Role, u.CreatedAt);
}