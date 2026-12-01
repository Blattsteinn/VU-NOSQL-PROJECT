using Chess.Api.Features.Challenges;
using StackExchange.Redis;

namespace Chess.Api.Features.Games;

public class GameStore
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromHours(6);

    private readonly IDatabase _redis;

    public GameStore(IConnectionMultiplexer redis)
    {
        _redis = redis.GetDatabase();
    }

    public void QueueCreate(ITransaction tx, Game game)
    {
        // WATCH player:{white}:game player:{black}:game
        tx.AddCondition(Condition.KeyNotExists($"player:{game.WhiteUserId}:game"));
        tx.AddCondition(Condition.KeyNotExists($"player:{game.BlackUserId}:game"));

        // SET player:{userId}:game {gameId} EX 21600 (for both players)
        _ = tx.StringSetAsync($"player:{game.WhiteUserId}:game", game.Id, Lifetime);
        _ = tx.StringSetAsync($"player:{game.BlackUserId}:game", game.Id, Lifetime);

        // HSET game:{id} white {userId} whiteUsername {name} black {userId} blackUsername {name} preset {preset} status {status} fen {fen} whiteMs {ms} blackMs {ms} createdAt {ms}
        // EXPIRE game:{id} 21600
        _ = tx.HashSetAsync($"game:{game.Id}", [
            new HashEntry("white", game.WhiteUserId),
            new HashEntry("whiteUsername", game.WhiteUsername),
            new HashEntry("black", game.BlackUserId),
            new HashEntry("blackUsername", game.BlackUsername),
            new HashEntry("preset", game.Preset.ToString()),
            new HashEntry("status", game.Status.ToString()),
            new HashEntry("fen", game.Fen),
            new HashEntry("whiteMs", game.WhiteMs),
            new HashEntry("blackMs", game.BlackMs),
            new HashEntry("createdAt", new DateTimeOffset(game.CreatedAt).ToUnixTimeMilliseconds())
        ]);
        _ = tx.KeyExpireAsync($"game:{game.Id}", Lifetime);
    }

    public async Task<Game?> LoadAsync(string id)
    {
        // HGETALL game:{id}
        var entries = await _redis.HashGetAllAsync($"game:{id}");
        if (entries.Length == 0)
            return null;

        var fields = entries.ToDictionary(e => e.Name.ToString(), e => e.Value.ToString());

        return new Game
        {
            Id = id,
            WhiteUserId = fields["white"],
            WhiteUsername = fields["whiteUsername"],
            BlackUserId = fields["black"],
            BlackUsername = fields["blackUsername"],
            Preset = Enum.Parse<Preset>(fields["preset"]),
            Status = Enum.Parse<GameStatus>(fields["status"]),
            Fen = fields["fen"],
            WhiteMs = long.Parse(fields["whiteMs"]),
            BlackMs = long.Parse(fields["blackMs"]),
            CreatedAt = DateTimeOffset.FromUnixTimeMilliseconds(long.Parse(fields["createdAt"])).UtcDateTime
        };
    }
}
