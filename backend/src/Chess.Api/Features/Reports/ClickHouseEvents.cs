using Chess.Api.Features.Games;
using Chess.Api.Features.Puzzles;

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
    PuzzleDifficulty Difficulty,
    List<string> Themes,
    bool Solved,
    int WrongMoves,
    long TimeMs,
    DateTime AttemptedAt);
