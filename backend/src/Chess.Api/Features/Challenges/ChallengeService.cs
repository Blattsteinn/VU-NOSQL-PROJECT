using Chess.Api.Common;
using Chess.Api.Features.Auth;
using Chess.Api.Features.Games;
using Microsoft.AspNetCore.SignalR;
using MongoDB.Driver;
using StackExchange.Redis;

namespace Chess.Api.Features.Challenges;

public class ChallengeService
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromSeconds(60);

    private readonly IDatabase _redis;
    private readonly IMongoCollection<User> _users;
    private readonly GameService _gameService;
    private readonly IHubContext<PlayHub> _playHub;

    public ChallengeService(IConnectionMultiplexer redis, IMongoDatabase db, GameService gameService, IHubContext<PlayHub> playHub)
    {
        _redis = redis.GetDatabase();
        _users = db.GetCollection<User>("users");
        _gameService = gameService;
        _playHub = playHub;
    }

    public async Task<ChallengeDto> CreateAsync(string userId, CreateChallengeRequestDto req)
    {
        var name = req.Username.ToLowerInvariant();
        var to = await _users.Find(u => u.UsernameNormalized == name).FirstOrDefaultAsync()
                 ?? throw new ApiException(404, "User not found");

        if (to.Id == userId)
            throw new ApiException(400, "Can't challenge yourself");

        var from = await _users.Find(u => u.Id == userId).FirstOrDefaultAsync()
                   ?? throw new ApiException(404, "User not found");

        var challenge = new Challenge
        {
            Id = Guid.NewGuid().ToString("N"),
            FromUserId = from.Id,
            FromUsername = from.Username,
            ToUserId = to.Id,
            ToUsername = to.Username,
            Preset = req.Preset,
            Color = req.Color!.Value,
            ExpiresAt = DateTime.UtcNow + Lifetime
        };
        var expiresAtMs = new DateTimeOffset(challenge.ExpiresAt).ToUnixTimeMilliseconds();

        var tx = _redis.CreateTransaction();

        // HSET challenge:{id} from {userId} fromUsername {name} to {userId} toUsername {name} preset {preset} color {color} expiresAt {ms}
        // EXPIRE challenge:{id} 60
        _ = tx.HashSetAsync($"challenge:{challenge.Id}", [
            new HashEntry("from", challenge.FromUserId),
            new HashEntry("fromUsername", challenge.FromUsername),
            new HashEntry("to", challenge.ToUserId),
            new HashEntry("toUsername", challenge.ToUsername),
            new HashEntry("preset", challenge.Preset.ToString()),
            new HashEntry("color", challenge.Color.ToString()),
            new HashEntry("expiresAt", expiresAtMs)
        ]);
        _ = tx.KeyExpireAsync($"challenge:{challenge.Id}", Lifetime);

        // ZADD challenges:in:{toUserId} {expiresAtMs} {id}
        // ZADD challenges:out:{fromUserId} {expiresAtMs} {id}
        // EXPIRE both 60: every member expires within 60 s of the latest ZADD, so the sets never outlive their challenges
        _ = tx.SortedSetAddAsync($"challenges:in:{challenge.ToUserId}", challenge.Id, expiresAtMs);
        _ = tx.SortedSetAddAsync($"challenges:out:{challenge.FromUserId}", challenge.Id, expiresAtMs);
        _ = tx.KeyExpireAsync($"challenges:in:{challenge.ToUserId}", Lifetime);
        _ = tx.KeyExpireAsync($"challenges:out:{challenge.FromUserId}", Lifetime);

        await tx.ExecuteAsync();

        var response = ToResponse(challenge);
        await _playHub.Clients.User(challenge.ToUserId).SendAsync("ChallengeReceived", response);

        return response;
    }

    public async Task<ChallengeListDto> ListAsync(string userId)
    {
        var incoming = await ReadIndexAsync($"challenges:in:{userId}");
        var outgoing = await ReadIndexAsync($"challenges:out:{userId}");

        return new ChallengeListDto(incoming, outgoing);
    }

    public async Task<ChallengeDto> GetAsync(string userId, string id)
    {
        var challenge = await LoadAsync(id);

        if (challenge is null || (challenge.FromUserId != userId && challenge.ToUserId != userId))
            throw new ApiException(404, "Challenge not found");

        return ToResponse(challenge);
    }

    public async Task<GameDto> AcceptAsync(string userId, string id)
    {
        var challenge = await LoadAsync(id) ?? throw new ApiException(404, "Challenge not found");

        if (challenge.ToUserId != userId)
            throw new ApiException(403, "Only the challenged player can accept");

        var challenger = (Id: challenge.FromUserId, Name: challenge.FromUsername);
        var challenged = (Id: challenge.ToUserId, Name: challenge.ToUsername);

        var (white, black) = challenge.Color == Color.White
            ? (challenger, challenged)
            : (challenged, challenger);

        var challengeKey = $"challenge:{challenge.Id}";

        var tx = _redis.CreateTransaction();
        tx.AddCondition(Condition.KeyExists(challengeKey));
        _ = QueueRemoveChallenge(tx, challenge);
        var game = _gameService.QueueCreateGame(tx, white.Id, white.Name, black.Id, black.Name, challenge.Preset);

        if (!await tx.ExecuteAsync())
        {
            if (!await _redis.KeyExistsAsync(challengeKey))
                throw new ApiException(404, "Challenge not found");

            throw new ApiException(409, "You or your opponent is already in a game");
        }

        var response = GameService.ToResponse(game, []);
        await _playHub.Clients.Users([game.WhiteUserId, game.BlackUserId]).SendAsync("GameStarted", response);

        return response;
    }
    public async Task DeclineAsync(string userId, string id)
    {
        var challenge = await LoadAsync(id) ?? throw new ApiException(404, "Challenge not found");

        if (challenge.ToUserId != userId)
            throw new ApiException(403, "Only the challenged player can decline");

        await RemoveAsync(challenge);
        await _playHub.Clients.User(challenge.FromUserId).SendAsync("ChallengeDeclined", ToResponse(challenge));
    }

    public async Task CancelAsync(string userId, string id)
    {
        var challenge = await LoadAsync(id) ?? throw new ApiException(404, "Challenge not found");

        if (challenge.FromUserId != userId)
            throw new ApiException(403, "Only the challenger can cancel");

        await RemoveAsync(challenge);
        await _playHub.Clients.User(challenge.ToUserId).SendAsync("ChallengeCancelled", ToResponse(challenge));
    }

    private async Task<List<ChallengeDto>> ReadIndexAsync(string key)
    {
        var nowMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        // ZREMRANGEBYSCORE {key} -inf {now}
        await _redis.SortedSetRemoveRangeByScoreAsync(key, double.NegativeInfinity, nowMs);

        // ZRANGE {key} 0 -1
        var ids = await _redis.SortedSetRangeByRankAsync(key);

        var challenges = new List<ChallengeDto>();
        foreach (var id in ids)
        {
            // The hash may have been removed between ZRANGE and HGETALL
            var challenge = await LoadAsync(id.ToString());
            if (challenge is not null)
                challenges.Add(ToResponse(challenge));
        }

        return challenges;
    }

    private async Task<Challenge?> LoadAsync(string id)
    {
        // HGETALL challenge:{id}
        var entries = await _redis.HashGetAllAsync($"challenge:{id}");
        if (entries.Length == 0)
            return null;

        var fields = entries.ToDictionary(e => e.Name.ToString(), e => e.Value.ToString());

        return new Challenge
        {
            Id = id,
            FromUserId = fields["from"],
            FromUsername = fields["fromUsername"],
            ToUserId = fields["to"],
            ToUsername = fields["toUsername"],
            Preset = Enum.Parse<Preset>(fields["preset"]),
            Color = Enum.Parse<Color>(fields["color"]),
            ExpiresAt = DateTimeOffset.FromUnixTimeMilliseconds(long.Parse(fields["expiresAt"])).UtcDateTime
        };
    }

    private async Task RemoveAsync(Challenge challenge)
    {
        // can race so is a transaction
        var tx = _redis.CreateTransaction();

        var deleted = QueueRemoveChallenge(tx, challenge);

        await tx.ExecuteAsync();

        if (!await deleted)
            throw new ApiException(404, "Challenge not found");
    }

    // queues the commands that remove a challenge on a transaction
    private static Task<bool> QueueRemoveChallenge(ITransaction tx, Challenge challenge)
    {
        // DEL challenge:{id}
        // ZREM challenges:in:{toUserId} {id}
        // ZREM challenges:out:{fromUserId} {id}
        var deleted = tx.KeyDeleteAsync($"challenge:{challenge.Id}");
        _ = tx.SortedSetRemoveAsync($"challenges:in:{challenge.ToUserId}", challenge.Id);
        _ = tx.SortedSetRemoveAsync($"challenges:out:{challenge.FromUserId}", challenge.Id);

        return deleted;
    }

    private static ChallengeDto ToResponse(Challenge c) =>
        new(c.Id, c.FromUsername, c.ToUsername, c.Preset, c.Color, c.ExpiresAt);
}
