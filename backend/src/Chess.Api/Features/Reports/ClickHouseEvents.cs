using Chess.Api.Features.Games;

namespace Chess.Api.Features.Reports;

public record GameFinishedEvent(
    string GameId,
    string Source,
    string Category,
    string WhiteUserId,
    string BlackUserId,
    string WhiteUsername,
    string BlackUsername,
    int? WhiteElo,
    int? BlackElo,
    GameResult Result,
    Termination Termination,
    string Eco,
    string Opening,
    int PlyCount,
    DateTime StartedAt,
    DateTime FinishedAt);

public record MovePlayedEvent(string GameId, string Source, int Ply, string Uci, long ThinkMs, DateTime PlayedAt);

public record PuzzleAttemptedEvent(
    string UserId,
    string PuzzleId,
    string Difficulty,
    List<string> Themes,
    bool Solved,
    long TimeMs,
    DateTime AttemptedAt);

public record UserEvent(
    UserEventType EventType,
    string UserId,
    DateTime At,
    int BirthYear = 0,
    string GameId = "",
    long SessionMs = 0);

public enum UserEventType
{
    Registration,
    Login,
    Logout,
    ChallengeSent,
    ChallengeAccepted,
    GameStarted
}
