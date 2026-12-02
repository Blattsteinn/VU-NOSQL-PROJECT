namespace Chess.Api.Infrastructure;

public class ClickHouseClient
{
    private readonly HttpClient _http;
    private readonly string _database;

    public ClickHouseClient(HttpClient http, string database)
    {
        _http = http;
        _database = database;
    }

    public async Task CreateDatabaseAsync()
    {
        await PostAsync("/", $"CREATE DATABASE IF NOT EXISTS {_database}");
    }

    public async Task ExecuteAsync(string sql)
    {
        await PostAsync($"/?database={Uri.EscapeDataString(_database)}", sql);
    }

    private async Task PostAsync(string path, string sql)
    {
        using var response = await _http.PostAsync(path, new StringContent(sql));

        if (!response.IsSuccessStatusCode)
            throw new InvalidOperationException($"ClickHouse query failed: {await response.Content.ReadAsStringAsync()}");
    }
}
