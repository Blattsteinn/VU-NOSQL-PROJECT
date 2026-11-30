using System.ComponentModel.DataAnnotations;

namespace Chess.Api.Features.Challenges;

// default for enums is 0 
// so color needs to be nullable
public record CreateChallengeRequestDto(
    [Required] string Username,
    Preset Preset,
    [Required] Color? Color);

public record ChallengeDto(string Id, string FromUsername, string ToUsername, Preset Preset, Color Color, DateTime ExpiresAt);

public record ChallengeListDto(List<ChallengeDto> Incoming, List<ChallengeDto> Outgoing);
