using System.Threading.Channels;

namespace Chess.Api.Features.Reports;

// services add events here without waiting for ClickHouse
// ClickHouseEventWriter writes them every second
// 
public class ClickHouseEventQueue
{
    private readonly Channel<GameFinishedEvent> _gamesFinished = Channel.CreateUnbounded<GameFinishedEvent>();
    private readonly Channel<MovePlayedEvent> _movesPlayed = Channel.CreateUnbounded<MovePlayedEvent>();
    private readonly Channel<PuzzleAttemptedEvent> _puzzlesAttempted = Channel.CreateUnbounded<PuzzleAttemptedEvent>();
    private readonly Channel<UserEvent> _userEvents = Channel.CreateUnbounded<UserEvent>();

    public void Add(GameFinishedEvent e) => _gamesFinished.Writer.TryWrite(e);
    public void Add(MovePlayedEvent e) => _movesPlayed.Writer.TryWrite(e);
    public void Add(PuzzleAttemptedEvent e) => _puzzlesAttempted.Writer.TryWrite(e);
    public void Add(UserEvent e) => _userEvents.Writer.TryWrite(e);

    public List<GameFinishedEvent> TakeAllGamesFinished() => TakeEverythingQueued(_gamesFinished);
    public List<MovePlayedEvent> TakeAllMovesPlayed() => TakeEverythingQueued(_movesPlayed);
    public List<PuzzleAttemptedEvent> TakeAllPuzzlesAttempted() => TakeEverythingQueued(_puzzlesAttempted);
    public List<UserEvent> TakeAllUserEvents() => TakeEverythingQueued(_userEvents);

    // takes only what is queued right now, so events added meanwhile wait for the next write
    private static List<T> TakeEverythingQueued<T>(Channel<T> channel)
    {
        var events = new List<T>();
        while (channel.Reader.TryRead(out var e))
            events.Add(e);

        return events;
    }
}
