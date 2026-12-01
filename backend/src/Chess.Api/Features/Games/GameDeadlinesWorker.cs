namespace Chess.Api.Features.Games;

public class GameDeadlinesWorker : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromMilliseconds(250);

    private readonly GameStore _gameStore;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<GameDeadlinesWorker> _logger;

    public GameDeadlinesWorker(GameStore gameStore, IServiceScopeFactory scopeFactory, ILogger<GameDeadlinesWorker> logger)
    {
        _gameStore = gameStore;
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval);

        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                var dueIds = await _gameStore.LoadDueDeadlinesAsync(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
                if (dueIds.Count == 0)
                    continue;

                using var scope = _scopeFactory.CreateScope();
                var gameService = scope.ServiceProvider.GetRequiredService<GameService>();

                foreach (var id in dueIds)
                    await gameService.TimeOutIfDueAsync(id);
            }
            catch (Exception e)
            {
                _logger.LogError(e, "Checking game deadlines failed");
            }
        }
    }
}
