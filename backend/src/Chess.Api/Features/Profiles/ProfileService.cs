using Chess.Api.Common;
using Chess.Api.Features.Auth;
using Chess.Api.Features.Challenges;
using Chess.Api.Features.Games;
using Chess.Api.Features.Reports;
using Chess.Api.Infrastructure;
using MongoDB.Driver;

namespace Chess.Api.Features.Profiles;

public class ProfileService
{
    private readonly IMongoCollection<User> _users;
    private readonly IMongoCollection<FinishedGame> _games;
    private readonly ClickHouseClient _clickHouseClient;

    public ProfileService(IMongoDatabase db, ClickHouseClient clickHouseClient)
    {
        _users = db.GetCollection<User>("users");
        _games = db.GetCollection<FinishedGame>("games");
        _clickHouseClient = clickHouseClient;
    }

    public async Task<ProfileDto> GetProfileAsync(string username)
    {
        var user = await FindUserAsync(username);

        return new ProfileDto(
            user.Username,
            user.CreatedAt,
            Wins: await _games.CountDocumentsAsync(PlayerGames(user.Id, PlayerResult.Win, null)),
            Draws: await _games.CountDocumentsAsync(PlayerGames(user.Id, PlayerResult.Draw, null)),
            Losses: await _games.CountDocumentsAsync(PlayerGames(user.Id, PlayerResult.Loss, null)));
    }

    public async Task<AuthSuccessDto> UpdateAsync(string userId, UpdateProfileRequestDto req)
    {
        var updates = new List<UpdateDefinition<User>>();
        if (req.Email is not null)
            updates.Add(Builders<User>.Update.Set(u => u.Email, req.Email.ToLowerInvariant()));
        if (req.BirthYear is not null)
            updates.Add(Builders<User>.Update.Set(u => u.BirthYear, req.BirthYear.Value));

        if (updates.Count == 0)
            throw new ApiException(400, "Nothing to update", "Send an email, a birth year or both");

        User? user;
        try
        {
            user = await _users.FindOneAndUpdateAsync(
                u => u.Id == userId,
                Builders<User>.Update.Combine(updates),
                new FindOneAndUpdateOptions<User> { ReturnDocument = ReturnDocument.After });
        }
        catch (MongoCommandException e) when (e.Code == 11000)
        {
            throw new ApiException(409, "Email already taken");
        }

        if (user is null)
            throw new ApiException(404, "User not found");

        return new AuthSuccessDto(user.Id, user.Username, user.Email, user.BirthYear, user.Role, user.CreatedAt);
    }

    public async Task<PagedResult<MatchHistoryItemDto>> GetMatchHistoryAsync(
        string username, PlayerResult? result, Color? color, int page, int pageSize)
    {
        if (page < 1 || pageSize is < 1 or > 100)
            throw new ApiException(400, "Page must be 1 or more and page size between 1 and 100");

        var user = await FindUserAsync(username);
        var filter = PlayerGames(user.Id, result, color);

        var total = await _games.CountDocumentsAsync(filter);
        var games = await _games.Find(filter)
            .SortByDescending(g => g.FinishedAt)
            .Skip((page - 1) * pageSize)
            .Limit(pageSize)
            .ToListAsync();

        var items = games.Select(g => ToHistoryItem(g, user.Id)).ToList();

        return new PagedResult<MatchHistoryItemDto>(items, page, pageSize, total);
    }

    public async Task<PersonalStatsDto> GetStatsAsync(string username, PeriodQueryDto period)
    {
        var user = await FindUserAsync(username);

        var parameters = new Dictionary<string, string> { ["userId"] = user.Id };
        var playerGames = $$"""
            player_games AS
            (
                SELECT if(white_user_id = {userId:String}, 'white', 'black') AS color,
                       multiIf(result = 'draw', 'draw', (result = 'white_wins') = (color = 'white'), 'win', 'loss') AS player_result,
                       trim(splitByChar(':', opening)[1]) AS opening_family
                FROM games
                WHERE (white_user_id = {userId:String} OR black_user_id = {userId:String})
                  AND {{ReportService.PeriodFilter("started_at", period, parameters)}}
            )
            """;
        const string resultColumns = """
            count() AS game_count,
                   countIf(player_result = 'win') AS wins,
                   countIf(player_result = 'draw') AS draws,
                   countIf(player_result = 'loss') AS losses,
                   round(100 * (wins + draws / 2) / game_count, 1) AS score_percent
            """;

        var byColor = await _clickHouseClient.QueryAsync<ColorResultsDto>($$"""
            WITH {{playerGames}}
            SELECT color,
                   {{resultColumns}}
            FROM player_games
            GROUP BY color
            ORDER BY color DESC
            """, parameters);

        var openings = await _clickHouseClient.QueryAsync<PersonalOpeningDto>($$"""
            WITH {{playerGames}}
            SELECT opening_family,
                   {{resultColumns}}
            FROM player_games
            WHERE opening_family != ''
            GROUP BY opening_family
            ORDER BY game_count DESC
            LIMIT 10
            """, parameters);

        return new PersonalStatsDto(byColor, openings);
    }

    private async Task<User> FindUserAsync(string username)
    {
        var name = username.ToLowerInvariant();

        return await _users.Find(u => u.UsernameNormalized == name).FirstOrDefaultAsync()
               ?? throw new ApiException(404, "User not found");
    }

    private static FilterDefinition<FinishedGame> PlayerGames(string userId, PlayerResult? result, Color? color)
    {
        if (color is null)
            return Builders<FinishedGame>.Filter.Or(
                PlayerGames(userId, result, Color.White),
                PlayerGames(userId, result, Color.Black));

        var filter = color == Color.White
            ? Builders<FinishedGame>.Filter.Eq(g => g.WhiteUserId, userId)
            : Builders<FinishedGame>.Filter.Eq(g => g.BlackUserId, userId);

        if (result is not null)
            filter &= Builders<FinishedGame>.Filter.Eq(g => g.Result, GameResultFor(color.Value, result.Value));

        return filter;
    }

    private static GameResult GameResultFor(Color color, PlayerResult result) => result switch
    {
        PlayerResult.Draw => GameResult.Draw,
        PlayerResult.Win => color == Color.White ? GameResult.WhiteWins : GameResult.BlackWins,
        _ => color == Color.White ? GameResult.BlackWins : GameResult.WhiteWins
    };

    private static PlayerResult PlayerResultFor(Color color, GameResult result)
    {
        if (result == GameResult.Draw)
            return PlayerResult.Draw;

        var whiteWon = result == GameResult.WhiteWins;
        var playerWon = whiteWon == (color == Color.White);

        return playerWon ? PlayerResult.Win : PlayerResult.Loss;
    }

    private static MatchHistoryItemDto ToHistoryItem(FinishedGame g, string userId)
    {
        var color = g.WhiteUserId == userId ? Color.White : Color.Black;
        var opponent = color == Color.White ? g.BlackUsername : g.WhiteUsername;
        var moveCount = (g.Moves.Count + 1) / 2;

        return new MatchHistoryItemDto(
            g.Id, color, opponent, PlayerResultFor(color, g.Result), g.Termination, moveCount, g.Opening, g.FinishedAt);
    }
}
