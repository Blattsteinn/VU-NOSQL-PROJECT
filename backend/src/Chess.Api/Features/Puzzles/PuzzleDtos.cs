using System.ComponentModel.DataAnnotations;

namespace Chess.Api.Features.Puzzles;

public record PuzzleDto(
    string Id,
    string Fen,
    string OpponentMove,
    int Rating,
    PuzzleDifficulty Difficulty,
    List<string> Themes,
    int PlayerMoveCount);

public record PuzzleAttemptRequestDto(
    [Required, MinLength(1)] List<string> Moves,
    [Range(0, int.MaxValue)] int WrongMoves,
    [Range(0, long.MaxValue)] long TimeMs);

public record ShowSolutionRequestDto(
    [Range(0, int.MaxValue)] int WrongMoves,
    [Range(0, long.MaxValue)] long TimeMs);

public record PuzzleSolutionDto(List<string> Solution);

public record PuzzleProgressDto(PuzzleDifficulty Difficulty, int Solved, long Total);

public record PuzzleAttemptResultDto(PuzzleAttemptStatus Status, string? OpponentMove, List<string>? Solution);

public record PuzzleAttemptDto(
    string PuzzleId,
    int PuzzleRating,
    PuzzleDifficulty Difficulty,
    List<string> Themes,
    bool Solved,
    int WrongMoves,
    long TimeMs,
    DateTime AttemptedAt);
