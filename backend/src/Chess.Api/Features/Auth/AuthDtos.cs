using System.ComponentModel.DataAnnotations;

namespace Chess.Api.Features.Auth;

public record RegisterRequestDto(
    [Required, StringLength(20, MinimumLength = 3), RegularExpression("^[a-zA-Z0-9_]+$")] string Username,
    [Required, EmailAddress] string Email,
    [Required, StringLength(100, MinimumLength = 6)] string Password,
    [Range(1900, 2026)] int BirthYear);

public record LoginRequestDto(
    [Required] string Username,
    [Required] string Password);

public record AuthSuccessDto(string Id, string Username, string Email, int BirthYear, string Role, DateTime CreatedAt);