using Chess.Api.Common;
using Chess.Api.Features.Auth;
using Chess.Api.Features.Challenges;
using Chess.Api.Features.Reports;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Chess.Api.Features.Profiles;

[ApiController]
[Route("api/v1/users")]
public class ProfileController : ControllerBase
{
    private readonly ProfileService _profileService;

    public ProfileController(ProfileService profileService)
    {
        _profileService = profileService;
    }

    [Authorize]
    [HttpPatch("me")]
    public async Task<ActionResult<AuthSuccessDto>> Update(UpdateProfileRequestDto req)
        => Ok(await _profileService.UpdateAsync(User.GetUserId(), req));

    [HttpGet("{username}")]
    public async Task<ActionResult<ProfileDto>> Get(string username)
        => Ok(await _profileService.GetProfileAsync(username));

    [HttpGet("{username}/games")]
    public async Task<ActionResult<PagedResult<MatchHistoryItemDto>>> Games(
        string username,
        [FromQuery] PlayerResult? result,
        [FromQuery] Color? color,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20)
        => Ok(await _profileService.GetMatchHistoryAsync(username, result, color, page, pageSize));

    [HttpGet("{username}/stats")]
    public async Task<ActionResult<PersonalStatsDto>> Stats(string username, [FromQuery] PeriodQueryDto period)
        => Ok(await _profileService.GetStatsAsync(username, period));
}
