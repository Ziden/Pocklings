using Microsoft.AspNetCore.Mvc;
using Pocklings.Backend.Models;
using Pocklings.Backend.Services;
using Pocklings.GameLogic.Models;

namespace Pocklings.Backend.Controllers;

/// <summary>
/// Development-only endpoint — only functional when the server runs with
/// <c>ASPNETCORE_ENVIRONMENT=Development</c> and the active
/// <see cref="IPlayFabService"/> is <see cref="LocalFilePlayFabService"/>.
///
/// Route:
///   POST /dev/login — get a JWT without a PlayFab session ticket
///
/// Cheat functionality is implemented as privileged <see cref="IGameCommand"/>
/// implementations (e.g. <c>CheatResetSave</c>) sent through the normal
/// <c>POST /game/command</c> pipeline. The server rejects them in non-Development
/// environments via <see cref="CommandDispatcher"/>.
/// </summary>
[ApiController]
[Route("dev")]
public sealed class DevController : ControllerBase
{
    private readonly IPlayFabService    _playFab;
    private readonly TokenService       _tokens;
    private readonly IWebHostEnvironment _env;

    public DevController(
        IPlayFabService     playFab,
        TokenService        tokens,
        IWebHostEnvironment env)
    {
        _playFab = playFab;
        _tokens  = tokens;
        _env     = env;
    }

    // ── POST /dev/login ───────────────────────────────────────────────────────

    /// <summary>
    /// Issues a JWT for the local dev player without requiring a PlayFab session
    /// ticket.  Creates a fresh save file if one does not yet exist.
    /// </summary>
    [HttpPost("login")]
    public async Task<IActionResult> DevLogin()
    {
        if (!_env.IsDevelopment())
            return NotFound();

        var playFabId = LocalFilePlayFabService.DevPlayerId;
        var data      = await _playFab.LoadGameDataAsync(playFabId);

        // First run: no save exists yet — create a fresh one.
        bool isNew = data.Get<Party>().Members.Count == 0 && data.Get<PlayerState>().Gold == 0;
        if (isNew)
            await _playFab.CreateNewGameDataAsync(playFabId);

        var token = _tokens.IssueToken(playFabId);
        return Ok(new LoginResponse(token));
    }
}
