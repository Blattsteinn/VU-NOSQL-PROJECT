using Chess.Api.Infrastructure;

namespace Chess.Api.Features.Reports;

public class ClickHouseEventWriter : BackgroundService
{
    private static readonly TimeSpan WriteInterval = TimeSpan.FromSeconds(1);

    private readonly ClickHouseEventQueue _clickHouseEventQueue;
    private readonly ClickHouseClient _clickHouseClient;
    private readonly ILogger<ClickHouseEventWriter> _logger;

    public ClickHouseEventWriter(ClickHouseEventQueue clickHouseEventQueue, ClickHouseClient clickHouseClient, ILogger<ClickHouseEventWriter> logger)
    {
        _clickHouseEventQueue = clickHouseEventQueue;
        _clickHouseClient = clickHouseClient;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(WriteInterval);

        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
                await WriteQueuedEventsAsync();
        }
        catch (OperationCanceledException)
        {
            // the app is stopping
        }

        // write what was queued during the last second before shutting down
        await WriteQueuedEventsAsync();
    }

    private async Task WriteQueuedEventsAsync()
    {
        await WriteBatchAsync("games", _clickHouseEventQueue.TakeAllGamesFinished());
        await WriteBatchAsync("moves", _clickHouseEventQueue.TakeAllMovesPlayed());
        await WriteBatchAsync("puzzle_attempts", _clickHouseEventQueue.TakeAllPuzzlesAttempted());
        await WriteBatchAsync("user_events", _clickHouseEventQueue.TakeAllUserEvents());
    }

    private async Task WriteBatchAsync<T>(string table, List<T> events)
    {
        var nothingQueued = events.Count == 0;
        if (nothingQueued)
            return;

        try
        {
            await _clickHouseClient.InsertRowsAsync(table, events);
        }
        catch (Exception e)
        {
            // analytics may lose a batch; gameplay must not stop because ClickHouse is down
            _logger.LogError(e, "Writing {Count} events to ClickHouse table {Table} failed", events.Count, table);
        }
    }
}
