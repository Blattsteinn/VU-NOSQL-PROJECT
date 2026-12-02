using System.Text.Json;
using System.Text.Json.Serialization;

namespace Chess.Api.Infrastructure;

public class ClickHouseClient
{
    // C# properties map to snake_case columns (GameId -> game_id), enums to snake_case values (WhiteWins -> white_wins)
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower) }
    };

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

    // INSERT INTO {table} FORMAT JSONEachRow, one JSON object per line
    public async Task InsertRowsAsync<T>(string table, List<T> rows)
    {
        var lines = rows.Select(row => JsonSerializer.Serialize(row, JsonOptions));
        var sql = $"INSERT INTO {table} FORMAT JSONEachRow\n" + string.Join("\n", lines);

        // best_effort lets ClickHouse read .NET's ISO 8601 dates ("2026-12-02T10:00:00.1234567Z")
        await PostAsync($"/?database={Uri.EscapeDataString(_database)}&date_time_input_format=best_effort", sql);
    }

    // runs a SELECT and reads one JSON object per row; {name:Type} placeholders in the SQL are filled from parameters
    public async Task<List<T>> QueryAsync<T>(string sql, Dictionary<string, string> parameters)
    {
        // 64-bit numbers such as count() come back as JSON numbers, not strings
        var path = $"/?database={Uri.EscapeDataString(_database)}&output_format_json_quote_64bit_integers=0";
        foreach (var (name, value) in parameters)
            path += $"&param_{name}={Uri.EscapeDataString(value)}";

        var body = await PostAsync(path, sql + "\nFORMAT JSONEachRow");

        return body
            .Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(row => JsonSerializer.Deserialize<T>(row, JsonOptions)!)
            .ToList();
    }

    private async Task<string> PostAsync(string path, string sql)
    {
        using var response = await _http.PostAsync(path, new StringContent(sql));
        var body = await response.Content.ReadAsStringAsync();

        if (!response.IsSuccessStatusCode)
            throw new InvalidOperationException($"ClickHouse query failed: {body}");

        return body;
    }
}
