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
    [Range(0, long.MaxValue)] long TimeMs);

public record PuzzleAttemptResultDto(PuzzleAttemptStatus Status, string? OpponentMove, List<string>? Solution);

public record PuzzleAttemptDto(
    string PuzzleId,
    int PuzzleRating,
    PuzzleDifficulty Difficulty,
    List<string> Themes,
    bool Solved,
    long TimeMs,
    DateTime AttemptedAt);
