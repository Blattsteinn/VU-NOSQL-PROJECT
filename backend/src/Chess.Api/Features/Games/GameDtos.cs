using Chess.Api.Features.Challenges;

namespace Chess.Api.Features.Games;

public record GameDto(
    string Id,
    string WhiteUsername,
    string BlackUsername,
    Preset Preset,
    GameStatus Status,
    string Fen,
    long WhiteMs,
    long BlackMs,
    DateTime CreatedAt);
