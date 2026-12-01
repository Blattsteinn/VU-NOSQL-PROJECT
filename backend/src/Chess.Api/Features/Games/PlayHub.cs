using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace Chess.Api.Features.Games;

[Authorize]
public class PlayHub : Hub
{
}
