using Chess.Api.Common;
using Chess.Api.Features.Challenges;
using StackExchange.Redis;

namespace Chess.Api.Features.Games;

public class GameService
{
    public const string StartFen = "rnbqkbnr/pppppppp/8/8/8/8/PPPPPPPP/RNBQKBNR w KQkq - 0 1";

    private const long ClassicMs = 30 * 60 * 1000;

    private readonly GameStore _gameStore;

    public GameService(GameStore gameStore)
    {
        _gameStore = gameStore;
    }

    // called when accepting a challenge
    public Game QueueCreateGame(ITransaction tx, string whiteUserId, string whiteUsername, string blackUserId, string blackUsername, Preset preset)
    {
        var game = new Game
        {
            Id = Guid.NewGuid().ToString("N"),
            WhiteUserId = whiteUserId,
            WhiteUsername = whiteUsername,
            BlackUserId = blackUserId,
            BlackUsername = blackUsername,
            Preset = preset,
            Status = GameStatus.Created,
            Fen = StartFen,
            WhiteMs = ClassicMs,
            BlackMs = ClassicMs,
            CreatedAt = DateTime.UtcNow
        };

        _gameStore.QueueCreate(tx, game);

        return game;
    }

    public async Task<GameDto> GetAsync(string id)
    {
        var game = await _gameStore.LoadAsync(id) ?? throw new ApiException(404, "Game not found");

        return ToResponse(game);
    }

    public static GameDto ToResponse(Game g) =>
        new(g.Id, g.WhiteUsername, g.BlackUsername, g.Preset, g.Status, g.Fen, g.WhiteMs, g.BlackMs, g.CreatedAt);
}
