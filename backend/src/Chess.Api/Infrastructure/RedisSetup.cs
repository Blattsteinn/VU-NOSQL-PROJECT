using StackExchange.Redis;

namespace Chess.Api.Infrastructure;

public static class RedisSetup
{
    public static IServiceCollection AddRedis(this IServiceCollection services, IConfiguration config)
    {
        var redis = ConnectionMultiplexer.Connect(config.GetConnectionString("Redis")!);
        services.AddSingleton<IConnectionMultiplexer>(redis);
        return services;
    }
}