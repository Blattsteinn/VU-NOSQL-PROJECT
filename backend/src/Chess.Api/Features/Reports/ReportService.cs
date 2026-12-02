using Chess.Api.Common;
using Chess.Api.Features.Auth;
using Chess.Api.Infrastructure;
using MongoDB.Driver;

namespace Chess.Api.Features.Reports;

public class ReportService
{
    private readonly ClickHouseClient _clickHouseClient;
    private readonly IMongoCollection<User> _users;

    public ReportService(ClickHouseClient clickHouseClient, IMongoDatabase db)
    {
        _clickHouseClient = clickHouseClient;
        _users = db.GetCollection<User>("users");
    }

    // R3
    public async Task<List<TerminationShareDto>> GetTerminationsAsync(string userId, PeriodQueryDto period)
    {
        await EnsureAdminAsync(userId);

        var parameters = new Dictionary<string, string>();
        return await _clickHouseClient.QueryAsync<TerminationShareDto>($$"""
            SELECT category,
                   termination,
                   count() AS game_count,
                   round(100 * count() / sum(count()) OVER (PARTITION BY category), 1) AS percent
            FROM games
            WHERE {{PeriodFilter("started_at", period, parameters)}}
            GROUP BY category, termination
            ORDER BY category, game_count DESC
            """, parameters);
    }

    // R4
    public async Task<List<ColorScoreDto>> GetColorScoresAsync(string userId, PeriodQueryDto period, int bandSize)
    {
        await EnsureAdminAsync(userId);

        if (bandSize is < 50 or > 1000)
            throw new ApiException(400, "Band size must be between 50 and 1000");

        var parameters = new Dictionary<string, string> { ["bandSize"] = bandSize.ToString() };
        return await _clickHouseClient.QueryAsync<ColorScoreDto>($$"""
            SELECT intDiv(intDiv(white_elo + black_elo, 2), {bandSize:UInt16}) * {bandSize:UInt16} AS band_from,
                   band_from + {bandSize:UInt16} - 1 AS band_to,
                   count() AS game_count,
                   countIf(result = 'white_wins') AS white_wins,
                   countIf(result = 'draw') AS draws,
                   countIf(result = 'black_wins') AS black_wins,
                   round(100 * (white_wins + draws / 2) / game_count, 1) AS white_score_percent,
                   round(100 - white_score_percent, 1) AS black_score_percent
            FROM games
            WHERE white_elo IS NOT NULL AND black_elo IS NOT NULL
              AND {{PeriodFilter("started_at", period, parameters)}}
            GROUP BY band_from
            ORDER BY band_from
            """, parameters);
    }

    // R5: openings are grouped by family
    //  e.g. Sicilian Defense: x Variation" is Sicilian Defense
    public async Task<List<OpeningStatsDto>> GetOpeningsAsync(PeriodQueryDto period, int? minRating, int? maxRating)
    {
        var parameters = new Dictionary<string, string>();
        var ratingConditions = new List<string> { "1" };

        if (minRating is not null)
        {
            ratingConditions.Add("intDiv(white_elo + black_elo, 2) >= {minRating:UInt16}");
            parameters["minRating"] = minRating.Value.ToString();
        }

        if (maxRating is not null)
        {
            ratingConditions.Add("intDiv(white_elo + black_elo, 2) <= {maxRating:UInt16}");
            parameters["maxRating"] = maxRating.Value.ToString();
        }

        return await _clickHouseClient.QueryAsync<OpeningStatsDto>($$"""
            SELECT trim(splitByChar(':', opening)[1]) AS opening_family,
                   count() AS game_count,
                   countIf(result = 'white_wins') AS white_wins,
                   countIf(result = 'draw') AS draws,
                   countIf(result = 'black_wins') AS black_wins,
                   round(100 * (white_wins + draws / 2) / game_count, 1) AS white_score_percent
            FROM games
            WHERE opening != ''
              AND {{string.Join(" AND ", ratingConditions)}}
              AND {{PeriodFilter("started_at", period, parameters)}}
            GROUP BY opening_family
            ORDER BY game_count DESC
            LIMIT 20
            """, parameters);
    }

    // R6
    public async Task<List<GameLengthDto>> GetGameLengthsAsync(string userId, PeriodQueryDto period)
    {
        await EnsureAdminAsync(userId);

        var parameters = new Dictionary<string, string>();
        return await _clickHouseClient.QueryAsync<GameLengthDto>($$"""
            SELECT category,
                   count() AS game_count,
                   round(avg(ply_count) / 2, 1) AS average_moves,
                   round(avg(dateDiff('second', started_at, finished_at))) AS average_duration_seconds
            FROM games
            WHERE {{PeriodFilter("started_at", period, parameters)}}
            GROUP BY category
            ORDER BY game_count DESC
            """, parameters);
    }

    // R7
    public async Task<List<ThinkingTimeDto>> GetThinkingTimesAsync(string userId, PeriodQueryDto period)
    {
        await EnsureAdminAsync(userId);

        var parameters = new Dictionary<string, string>();
        return await _clickHouseClient.QueryAsync<ThinkingTimeDto>($$"""
            SELECT g.category AS category,
                   multiIf(m.ply <= 20, 'opening', m.ply <= 60, 'middlegame', 'endgame') AS phase,
                   count() AS move_count,
                   round(avg(m.think_ms)) AS average_think_ms
            FROM moves AS m
            INNER JOIN games AS g ON m.game_id = g.game_id
            WHERE {{PeriodFilter("m.played_at", period, parameters)}}
            GROUP BY category, phase
            ORDER BY category, indexOf(['opening', 'middlegame', 'endgame'], phase)
            """, parameters);
    }

    // R10
    public async Task<PuzzleSolveRatesDto> GetPuzzleSolveRatesAsync(string userId, PeriodQueryDto period)
    {
        await EnsureAdminAsync(userId);

        var parameters = new Dictionary<string, string>();
        var periodFilter = PeriodFilter("attempted_at", period, parameters);

        var byDifficulty = await _clickHouseClient.QueryAsync<PuzzleSolveRateDto>($$"""
            SELECT difficulty AS name,
                   count() AS attempt_count,
                   round(100 * avg(solved), 1) AS solved_percent,
                   round(avg(wrong_moves), 2) AS average_wrong_moves
            FROM puzzle_attempts
            WHERE {{periodFilter}}
            GROUP BY difficulty
            ORDER BY indexOf(['easy', 'medium', 'hard'], difficulty)
            """, parameters);

        var byTheme = await _clickHouseClient.QueryAsync<PuzzleSolveRateDto>($$"""
            SELECT arrayJoin(themes) AS name,
                   count() AS attempt_count,
                   round(100 * avg(solved), 1) AS solved_percent,
                   round(avg(wrong_moves), 2) AS average_wrong_moves
            FROM puzzle_attempts
            WHERE {{periodFilter}}
            GROUP BY name
            ORDER BY attempt_count DESC
            LIMIT 30
            """, parameters);

        return new PuzzleSolveRatesDto(byDifficulty, byTheme);
    }

    private async Task EnsureAdminAsync(string userId)
    {
        var user = await _users.Find(u => u.Id == userId).FirstOrDefaultAsync();

        var isAdmin = user?.Role == "admin";
        if (!isAdmin)
            throw new ApiException(403, "Only admins can see this report");
    }

    private static string PeriodFilter(string column, PeriodQueryDto period, Dictionary<string, string> parameters)
    {
        var conditions = new List<string> { "1" };

        if (period.From is not null)
        {
            conditions.Add($"toDate({column}) >= {{from:Date}}");
            parameters["from"] = period.From.Value.ToString("yyyy-MM-dd");
        }

        if (period.To is not null)
        {
            conditions.Add($"toDate({column}) <= {{to:Date}}");
            parameters["to"] = period.To.Value.ToString("yyyy-MM-dd");
        }

        return string.Join(" AND ", conditions);
    }
}
