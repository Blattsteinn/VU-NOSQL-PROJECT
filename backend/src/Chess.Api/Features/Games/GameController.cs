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

    [HttpGet("{id}")]
    public async Task<ActionResult<GameDto>> Get(string id)
        => Ok(await _gameService.GetAsync(id));

    [Authorize]
    [HttpPost("{id}/moves")]
    public async Task<ActionResult<MoveDto>> Move(string id, MakeMoveRequestDto req)
        => Ok(await _gameService.MakeMoveAsync(User.GetUserId(), id, req.Uci));
}
