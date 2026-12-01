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
}
