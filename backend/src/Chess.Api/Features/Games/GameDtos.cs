using System.ComponentModel.DataAnnotations;
using Chess.Api.Features.Challenges;

namespace Chess.Api.Features.Games;

public record GameDto(
    string Id,
    string WhiteUsername,
    string BlackUsername,
    Preset? Preset,
    GameStatus Status,
    string Fen,
    long WhiteMs,
    long BlackMs,
    List<string> Moves,
    DateTime CreatedAt,
    DateTime? LastMoveAt,
    GameResult? Result,
    Termination? Termination);

public record MakeMoveRequestDto(
    [Required, RegularExpression("^[a-h][1-8][a-h][1-8][qrbn]?$", ErrorMessage = "Move must be in UCI notation")] string Uci);

public record MoveDto(
    string GameId,
    string Uci,
    string San,
    string Fen,
    long WhiteMs,
    long BlackMs,
    int Ply,
    GameStatus Status,
    GameResult? Result,
    Termination? Termination);

public record GameEndedDto(string GameId, GameResult Result, Termination Termination);

public record GameAbortedDto(string GameId);
