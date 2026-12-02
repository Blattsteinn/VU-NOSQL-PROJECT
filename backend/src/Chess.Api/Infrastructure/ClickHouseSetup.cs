namespace Chess.Api.Infrastructure;

public static class ClickHouseSetup
{
    public static IServiceCollection AddClickHouse(this IServiceCollection services, IConfiguration config)
    {
        var http = new HttpClient { BaseAddress = new Uri(config["ClickHouse:Url"]!) };
        http.DefaultRequestHeaders.Add("X-ClickHouse-User", config["ClickHouse:User"]);
        http.DefaultRequestHeaders.Add("X-ClickHouse-Key", config["ClickHouse:Password"]);

        services.AddSingleton(new ClickHouseClient(http, config["ClickHouse:Database"] ?? "chess"));
        return services;
    }
}
