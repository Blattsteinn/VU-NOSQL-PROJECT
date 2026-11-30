using System.Security.Cryptography;
using StackExchange.Redis;

namespace Chess.Api.Features.Auth;

public class SessionStore
{
    public const string CookieName = "sid";
    public static readonly TimeSpan Lifetime = TimeSpan.FromDays(7);

    private readonly IDatabase _redis;

    public SessionStore(IConnectionMultiplexer redis)
    {
        _redis = redis.GetDatabase();
    }

    private static string Key(string token) => $"session:{token}";

    public async Task<string> CreateAsync(string userId)
    {
        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));

        await _redis.StringSetAsync(Key(token), userId, Lifetime);

        return token;
    }

    public async Task<string?> GetAsync(string token)
    {
        // renews on another get requests
        var userId = await _redis.StringGetSetExpiryAsync(Key(token), Lifetime);

        return userId.IsNull ? null : userId.ToString();
    }

    public async Task DeleteAsync(string token)
    {
        await _redis.KeyDeleteAsync(Key(token));
    }
}
