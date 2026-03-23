using Microsoft.AspNetCore.Mvc;
using Pocklings.Backend.Models;
using Pocklings.Backend.Services;

namespace Pocklings.Backend.Controllers;

[ApiController]
[Route("session")]
public sealed class SessionController : ControllerBase
{
    private readonly IPlayFabService _playFab;
    private readonly TokenService     _tokens;

    public SessionController(IPlayFabService playFab, TokenService tokens)
    {
        _playFab = playFab;
        _tokens  = tokens;
    }

    /// <summary>Exchange a PlayFab session ticket for a backend JWT.</summary>
    [HttpPost("login")]
    public async Task<IActionResult> Login([FromBody] LoginRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.SessionTicket))
            return BadRequest(new ErrorResponse("InvalidRequest", "SessionTicket is required."));

        string playFabId;
        try
        {
            playFabId = await _playFab.AuthenticateSessionTicketAsync(request.SessionTicket);
        }
        catch (UnauthorizedAccessException ex)
        {
            return Unauthorized(new ErrorResponse("Unauthorized", ex.Message));
        }

        // Ensure game state exists (first login creates it)
        try
        {
            await _playFab.LoadGameDataAsync(playFabId);
        }
        catch
        {
            await _playFab.CreateNewGameDataAsync(playFabId);
        }

        var token = _tokens.IssueToken(playFabId);
        return Ok(new LoginResponse(token));
    }
}
