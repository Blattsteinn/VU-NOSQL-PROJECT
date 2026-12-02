using Chess.Api.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Chess.Api.Features.Reports;

[ApiController]
[Route("api/v1/analytics")]
public class ReportController : ControllerBase
{
    private readonly ReportService _reportService;

    public ReportController(ReportService reportService)
    {
        _reportService = reportService;
    }

    [Authorize]
    [HttpGet("terminations")]
    public async Task<ActionResult<List<TerminationShareDto>>> Terminations([FromQuery] PeriodQueryDto period)
        => Ok(await _reportService.GetTerminationsAsync(User.GetUserId(), period));

    [Authorize]
    [HttpGet("colors")]
    public async Task<ActionResult<List<ColorScoreDto>>> Colors([FromQuery] PeriodQueryDto period, [FromQuery] int bandSize = 200)
        => Ok(await _reportService.GetColorScoresAsync(User.GetUserId(), period, bandSize));

    [HttpGet("openings")]
    public async Task<ActionResult<List<OpeningStatsDto>>> Openings([FromQuery] PeriodQueryDto period, [FromQuery] int? minRating, [FromQuery] int? maxRating)
        => Ok(await _reportService.GetOpeningsAsync(period, minRating, maxRating));

    [Authorize]
    [HttpGet("game-length")]
    public async Task<ActionResult<List<GameLengthDto>>> GameLength([FromQuery] PeriodQueryDto period)
        => Ok(await _reportService.GetGameLengthsAsync(User.GetUserId(), period));

    [Authorize]
    [HttpGet("thinking-time")]
    public async Task<ActionResult<List<ThinkingTimeDto>>> ThinkingTime([FromQuery] PeriodQueryDto period)
        => Ok(await _reportService.GetThinkingTimesAsync(User.GetUserId(), period));

    [Authorize]
    [HttpGet("puzzles")]
    public async Task<ActionResult<PuzzleSolveRatesDto>> Puzzles([FromQuery] PeriodQueryDto period)
        => Ok(await _reportService.GetPuzzleSolveRatesAsync(User.GetUserId(), period));
}
