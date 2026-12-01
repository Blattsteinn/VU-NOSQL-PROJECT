using Chess.Api.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Chess.Api.Features.Games;

[ApiController]
[Route("api/v1/games")]
public class GameController : ControllerBase
{
    private readonly GameService _gameService;

    public GameController(GameService gameService)
    {
        _gameService = gameService;
    }

    [Authorize]
    [HttpGet("current")]
    public async Task<ActionResult<GameDto>> GetCurrent()
        => Ok(await _gameService.GetCurrentAsync(User.GetUserId()));

    [HttpGet("{id}")]
    public async Task<ActionResult<GameDto>> Get(string id)
        => Ok(await _gameService.GetAsync(id));

    [Authorize]
    [HttpPost("{id}/moves")]
    public async Task<ActionResult<MoveDto>> Move(string id, MakeMoveRequestDto req)
        => Ok(await _gameService.MakeMoveAsync(User.GetUserId(), id, req.Uci));

    [Authorize]
    [HttpPost("{id}/resign")]
    public async Task<IActionResult> Resign(string id)
    {
        await _gameService.ResignAsync(User.GetUserId(), id);
        return NoContent();
    }

    [Authorize]
    [HttpPost("{id}/abort")]
    public async Task<IActionResult> Abort(string id)
    {
        await _gameService.AbortAsync(User.GetUserId(), id);
        return NoContent();
    }
}
