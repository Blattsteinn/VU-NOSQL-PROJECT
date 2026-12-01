using Chess.Api.Common;
using Chess.Api.Features.Games;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Chess.Api.Features.Challenges;

[ApiController]
[Authorize]
[Route("api/v1/challenges")]
public class ChallengeController : ControllerBase
{
    private readonly ChallengeService _challengeService;

    public ChallengeController(ChallengeService challengeService)
    {
        _challengeService = challengeService;
    }

    [HttpPost]
    public async Task<ActionResult<ChallengeDto>> Post(CreateChallengeRequestDto req)
        => StatusCode(201, await _challengeService.CreateAsync(User.GetUserId(), req));

    [HttpGet]
    public async Task<ActionResult<ChallengeListDto>> List()
        => Ok(await _challengeService.ListAsync(User.GetUserId()));

    [HttpGet("{id}")]
    public async Task<ActionResult<ChallengeDto>> Get(string id)
        => Ok(await _challengeService.GetAsync(User.GetUserId(), id));

    [HttpPost("{id}/accept")]
    public async Task<ActionResult<GameDto>> Accept(string id)
        => StatusCode(201, await _challengeService.AcceptAsync(User.GetUserId(), id));

    [HttpPost("{id}/decline")]
    public async Task<IActionResult> Decline(string id)
    {
        await _challengeService.DeclineAsync(User.GetUserId(), id);
        return NoContent();
    }

    // counts as cancel
    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(string id)
    {
        await _challengeService.CancelAsync(User.GetUserId(), id);
        return NoContent();
    }
}
