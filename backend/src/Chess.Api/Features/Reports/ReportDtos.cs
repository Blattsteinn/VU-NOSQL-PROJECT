using Chess.Api.Features.Games;

namespace Chess.Api.Features.Reports;

public record PeriodQueryDto(DateOnly? From, DateOnly? To);

public record TerminationShareDto(string Category, Termination Termination, long GameCount, double Percent);

public record ColorScoreDto(
    int BandFrom,
    int BandTo,
    long GameCount,
    long WhiteWins,
    long Draws,
    long BlackWins,
    double WhiteScorePercent,
    double BlackScorePercent);

public record OpeningStatsDto(string OpeningFamily, long GameCount, long WhiteWins, long Draws, long BlackWins, double WhiteScorePercent);

public record GameLengthDto(string Category, long GameCount, double AverageMoves, double AverageDurationSeconds);

public record ThinkingTimeDto(string Category, string Phase, long MoveCount, double AverageThinkMs);

public record PuzzleSolveRateDto(string Name, long AttemptCount, double SolvedPercent, double AverageWrongMoves);

public record PuzzleSolveRatesDto(List<PuzzleSolveRateDto> ByDifficulty, List<PuzzleSolveRateDto> ByTheme);
