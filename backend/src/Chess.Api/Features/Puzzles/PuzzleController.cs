using Chess.Api.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Chess.Api.Features.Puzzles;

[ApiController]
[Route("api/v1/puzzles")]
public class PuzzleController : ControllerBase
{
    private readonly PuzzleService _puzzleService;

    public PuzzleController(PuzzleService puzzleService)
    {
        _puzzleService = puzzleService;
    }

    [Authorize]
    [HttpGet("next")]
    public async Task<ActionResult<PuzzleDto>> Next([FromQuery] PuzzleDifficulty difficulty)
        => Ok(await _puzzleService.GetNextAsync(User.GetUserId(), difficulty));

    [Authorize]
    [HttpGet("progress")]
    public async Task<ActionResult<List<PuzzleProgressDto>>> Progress()
        => Ok(await _puzzleService.GetProgressAsync(User.GetUserId()));

    [HttpGet("themes")]
    public async Task<ActionResult<List<string>>> Themes()
        => Ok(await _puzzleService.GetThemesAsync());

    [HttpGet("{id}")]
    public async Task<ActionResult<PuzzleDto>> Get(string id)
        => Ok(await _puzzleService.GetAsync(id));

    [Authorize]
    [HttpPost("{id}/attempts")]
    public async Task<ActionResult<PuzzleAttemptResultDto>> Attempt(string id, PuzzleAttemptRequestDto req)
        => Ok(await _puzzleService.AttemptAsync(User.GetUserId(), id, req));

    [Authorize]
    [HttpPost("{id}/solution")]
    public async Task<ActionResult<PuzzleSolutionDto>> ShowSolution(string id, ShowSolutionRequestDto req)
        => Ok(await _puzzleService.ShowSolutionAsync(User.GetUserId(), id, req));

    [Authorize]
    [HttpGet("/api/v1/users/me/puzzle-history")]
    public async Task<ActionResult<PagedResult<PuzzleAttemptDto>>> History([FromQuery] int page = 1, [FromQuery] int pageSize = 20)
        => Ok(await _puzzleService.GetHistoryAsync(User.GetUserId(), page, pageSize));
}
