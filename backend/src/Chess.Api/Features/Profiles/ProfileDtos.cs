using System.ComponentModel.DataAnnotations;
using Chess.Api.Features.Challenges;
using Chess.Api.Features.Games;

namespace Chess.Api.Features.Profiles;

public record ProfileDto(string Username, DateTime CreatedAt, long Wins, long Draws, long Losses);

public record UpdateProfileRequestDto(
    [EmailAddress] string? Email,
    [Range(1900, 2026)] int? BirthYear);

public record MatchHistoryItemDto(
    string GameId,
    Color Color,
    string OpponentUsername,
    PlayerResult Result,
    Termination Termination,
    int MoveCount,
    string? Opening,
    DateTime FinishedAt);

public record ColorResultsDto(Color Color, long GameCount, long Wins, long Draws, long Losses, double ScorePercent);

public record PersonalOpeningDto(string OpeningFamily, long GameCount, long Wins, long Draws, long Losses, double ScorePercent);

public record PersonalStatsDto(List<ColorResultsDto> ByColor, List<PersonalOpeningDto> Openings);

public enum PlayerResult
{
    Win,
    Draw,
    Loss
}
