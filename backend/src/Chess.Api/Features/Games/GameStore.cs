using Chess.Api.Features.Challenges;
using StackExchange.Redis;

namespace Chess.Api.Features.Games;

public class GameStore
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromHours(6);
    private static readonly TimeSpan LockTimeout = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan LockRetryDelay = TimeSpan.FromMilliseconds(50);
    private const int LockAttempts = 10;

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
            CreatedAt = FromUnixMs(fields["createdAt"]),
            LastMoveAt = fields.TryGetValue("lastMoveAt", out var lastMoveAt) ? FromUnixMs(lastMoveAt) : null
        };
    }

    public async Task<List<string>> LoadMovesAsync(string id)
    {
        // LRANGE game:{id}:moves 0 -1
        var moves = await _redis.ListRangeAsync($"game:{id}:moves");

        return moves.Select(m => m.ToString()).ToList();
    }

    public async Task<string?> TakeLockAsync(string id)
    {
        var token = Guid.NewGuid().ToString("N");

        for (var attempt = 0; attempt < LockAttempts; attempt++)
        {
            // SET lock:game:{id} {token} NX PX 2000
            if (await _redis.LockTakeAsync($"lock:game:{id}", token, LockTimeout))
                return token;

            await Task.Delay(LockRetryDelay);
        }

        return null;
    }

    public async Task ReleaseLockAsync(string id, string token)
    {
        // DEL lock:game:{id}, only if it still holds our token (it may have expired and been taken by someone else)
        await _redis.LockReleaseAsync($"lock:game:{id}", token);
    }

    public async Task SaveAfterMovingAsync(Game game, string uci, long? deadlineMs)
    {
        var tx = _redis.CreateTransaction();

        // HSET game:{id} status {status} fen {fen} whiteMs {ms} blackMs {ms} lastMoveAt {ms}
        _ = tx.HashSetAsync($"game:{game.Id}", [
            new HashEntry("status", game.Status.ToString()),
            new HashEntry("fen", game.Fen),
            new HashEntry("whiteMs", game.WhiteMs),
            new HashEntry("blackMs", game.BlackMs),
            new HashEntry("lastMoveAt", new DateTimeOffset(game.LastMoveAt!.Value).ToUnixTimeMilliseconds())
        ]);

        // RPUSH game:{id}:moves {uci}
        // EXPIREAT game:{id}:moves {createdAt + 6 h}: expires together with game:{id}
        _ = tx.ListRightPushAsync($"game:{game.Id}:moves", uci);
        _ = tx.KeyExpireAsync($"game:{game.Id}:moves", game.CreatedAt + Lifetime);

        if (deadlineMs is not null)
        {
            // ZADD games:deadlines {deadlineMs} {id}
            _ = tx.SortedSetAddAsync("games:deadlines", game.Id, deadlineMs.Value);
        }

        await tx.ExecuteAsync();
    }

    public async Task DeleteAsync(Game game)
    {
        var tx = _redis.CreateTransaction();

        // DEL game:{id} game:{id}:moves player:{white}:game player:{black}:game
        // ZREM games:deadlines {id}
        _ = tx.KeyDeleteAsync([
            $"game:{game.Id}",
            $"game:{game.Id}:moves",
            $"player:{game.WhiteUserId}:game",
            $"player:{game.BlackUserId}:game"
        ]);
        _ = tx.SortedSetRemoveAsync("games:deadlines", game.Id);

        await tx.ExecuteAsync();
    }

    public async Task<List<string>> LoadDueDeadlinesAsync(long nowMs)
    {
        // ZRANGEBYSCORE games:deadlines -inf {nowMs}
        var ids = await _redis.SortedSetRangeByScoreAsync("games:deadlines", double.NegativeInfinity, nowMs);

        return ids.Select(id => id.ToString()).ToList();
    }

    public async Task RemoveDeadlineAsync(string id)
    {
        // ZREM games:deadlines {id}
        await _redis.SortedSetRemoveAsync("games:deadlines", id);
    }

    public async Task<string?> LoadCurrentGameIdAsync(string userId)
    {
        // GET player:{userId}:game
        var gameId = await _redis.StringGetAsync($"player:{userId}:game");

        return gameId.IsNull ? null : gameId.ToString();
    }

    private static DateTime FromUnixMs(string ms) => DateTimeOffset.FromUnixTimeMilliseconds(long.Parse(ms)).UtcDateTime;
}
