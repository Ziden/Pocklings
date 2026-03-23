using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pocklings.Backend.Models;
using Pocklings.Backend.Services;
using Pocklings.GameLogic;
using Pocklings.GameLogic.Commands;
using Pocklings.GameLogic.Models;

namespace Pocklings.Backend.Controllers;

[ApiController]
[Route("game")]
[Authorize]
public sealed class GameController : ControllerBase
{
    private readonly IPlayFabService        _playFab;
    private readonly CommandDispatcher       _dispatcher;
    private readonly BatchCommandDispatcher  _batchDispatcher;
    private readonly TokenService            _tokens;

    public GameController(
        IPlayFabService        playFab,
        CommandDispatcher      dispatcher,
        BatchCommandDispatcher batchDispatcher,
        TokenService           tokens)
    {
        _playFab         = playFab;
        _dispatcher      = dispatcher;
        _batchDispatcher = batchDispatcher;
        _tokens          = tokens;
    }

    /// <summary>Returns the authoritative game state with its hash.</summary>
    [HttpGet("state")]
    public async Task<IActionResult> GetState()
    {
        var playFabId = _tokens.ExtractPlayFabId(User);
        var data      = await _playFab.LoadGameDataAsync(playFabId);
        var hash      = StateHasher.Hash(data);

        return Ok(new StateResponse(data.ToWireDict(), hash));
    }

    /// <summary>Execute a game command and return the updated hash.</summary>
    [HttpPost("command")]
    public async Task<IActionResult> ExecuteCommand([FromBody] CommandRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.CommandType))
            return BadRequest(new ErrorResponse("InvalidRequest", "CommandType is required."));

        var playFabId = _tokens.ExtractPlayFabId(User);

        IGameCommand command;
        try
        {
            command = CommandRegistry.Deserialize(request.CommandType, request.PayloadJson ?? "{}");
        }
        catch (NotSupportedException ex)
        {
            return BadRequest(new ErrorResponse("UnknownCommand", ex.Message));
        }

        DispatchResult result;
        try
        {
            result = await _dispatcher.DispatchAsync(playFabId, command, request.ClientHash);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new ErrorResponse("CommandFailed", ex.Message));
        }

        if (!result.IsSuccess)
        {
            return Conflict(new ConflictResponse(
                Error:      "HashMismatch",
                ServerHash: result.ServerHash,
                FullState:  result.Data.ToWireDict()));
        }

        return Ok(new CommandResponse(
            ServerHash:    result.ServerHash,
            UpdatedSlices: result.ChangedSlices.Select(t => t.Name).ToList()));
    }

    /// <summary>
    /// Replay a batch of offline commands and commit atomically.
    /// The client sends the hash it had before the first command and after the last.
    /// If both match the server replay the state is persisted in one round-trip.
    /// </summary>
    [HttpPost("batch-commit")]
    public async Task<IActionResult> BatchCommit([FromBody] BatchCommitRequest request)
    {
        if (request.Commands is null || request.Commands.Count == 0)
            return BadRequest(new ErrorResponse("InvalidRequest", "Commands list is empty."));

        var playFabId = _tokens.ExtractPlayFabId(User);

        var result = await _batchDispatcher.CommitAsync(playFabId, request);

        if (!result.IsSuccess)
        {
            return Conflict(new BatchDesyncResponse(
                Error:      "BatchDesync",
                ServerHash: result.ServerHash,
                FullState:  result.Data.ToWireDict()));
        }

        return Ok(new BatchCommitResponse(
            ServerHash: result.ServerHash,
            IsDesync:   false));
    }
}
