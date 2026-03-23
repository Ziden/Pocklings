using System.Collections.Generic;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Pocklings.Backend.Models;
using Pocklings.Backend.Services;
using Pocklings.GameLogic;
using Pocklings.GameLogic.Models;

namespace Pocklings.Backend.Tests;

/// <summary>Integration tests for the GameController using WebApplicationFactory with a mocked PlayFab.</summary>
public class GameControllerTests : IClassFixture<WebApplicationFactory<Program>>
{
    private static readonly GameData _freshState = GameData.CreateNew("test-player");

    private readonly WebApplicationFactory<Program> _factory;

    public GameControllerTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    // ── Helpers ─────────────────────────────────────────────────────────────

    private HttpClient BuildClient(Mock<IPlayFabService>? playFabOverride = null)
    {
        var mock = playFabOverride ?? BuildDefaultMock();

        return _factory.WithWebHostBuilder(b =>
        {
            // Override configuration via UseSetting
            b.UseSetting("Jwt:Secret",       "test-secret-key-32-chars-minimum!!");
            b.UseSetting("PlayFab:TitleId",  "TEST");
            b.UseSetting("PlayFab:SecretKey","TEST");

            b.ConfigureServices(services =>
            {
                services.AddSingleton(mock.Object);
            });
        }).CreateClient();
    }

    private static Mock<IPlayFabService> BuildDefaultMock()
    {
        var m = new Mock<IPlayFabService>();
        m.Setup(p => p.LoadGameDataAsync(It.IsAny<string>())).ReturnsAsync(_freshState);
        m.Setup(p => p.SaveChangedSlicesAsync(It.IsAny<string>(), It.IsAny<GameData>(), It.IsAny<IReadOnlySet<Type>>()))
         .Returns(Task.CompletedTask);
        return m;
    }

    private static string IssueTestToken()
    {
        var tokenHandler     = new System.IdentityModel.Tokens.Jwt.JwtSecurityTokenHandler();
        var tokenDescriptor  = new Microsoft.IdentityModel.Tokens.SecurityTokenDescriptor
        {
            Subject            = new System.Security.Claims.ClaimsIdentity(new[]
            {
                new System.Security.Claims.Claim("playfab_id", "test-player")
            }),
            Expires            = DateTime.UtcNow.AddHours(1),
            Issuer             = "pocklings-backend",
            Audience           = "pocklings-client",
            SigningCredentials = new Microsoft.IdentityModel.Tokens.SigningCredentials(
                new Microsoft.IdentityModel.Tokens.SymmetricSecurityKey(
                    System.Text.Encoding.UTF8.GetBytes("test-secret-key-32-chars-minimum!!")),
                Microsoft.IdentityModel.Tokens.SecurityAlgorithms.HmacSha256)
        };

        return tokenHandler.WriteToken(tokenHandler.CreateToken(tokenDescriptor));
    }

    // ── GET /game/state ──────────────────────────────────────────────────────

    [Fact]
    public async Task GetState_WithValidToken_Returns200()
    {
        var client = BuildClient();
        var token  = IssueTestToken();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var response = await client.GetAsync("/game/state");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task GetState_WithoutToken_Returns401()
    {
        var client   = BuildClient();
        var response = await client.GetAsync("/game/state");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task GetState_ResponseContainsHash()
    {
        var client = BuildClient();
        var token  = IssueTestToken();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var response = await client.GetAsync("/game/state");
        var body     = await response.Content.ReadAsStringAsync();
        var doc      = JsonDocument.Parse(body);

        Assert.True(doc.RootElement.TryGetProperty("serverHash", out _),
            "Response should include serverHash.");
    }

    // ── POST /game/command ───────────────────────────────────────────────────

    [Fact]
    public async Task ExecuteCommand_StartDungeonRun_Returns200()
    {
        var state  = _freshState;
        var hash   = StateHasher.Hash(state);

        var mock = BuildDefaultMock();
        mock.Setup(p => p.LoadGameDataAsync("test-player")).ReturnsAsync(state);

        var client = BuildClient(mock);
        var token  = IssueTestToken();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var request = new CommandRequest("StartDungeonRun", """{"seed":42}""", hash);
        var response = await client.PostAsJsonAsync("/game/command", request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task ExecuteCommand_HashMismatch_Returns409()
    {
        var client = BuildClient();
        var token  = IssueTestToken();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var request  = new CommandRequest("StartDungeonRun", """{"seed":42}""", "bad-hash");
        var response = await client.PostAsJsonAsync("/game/command", request);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task ExecuteCommand_HashMismatch_ResponseContainsServerHashAndFullState()
    {
        var client = BuildClient();
        var token  = IssueTestToken();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var request  = new CommandRequest("StartDungeonRun", """{"seed":42}""", "wrong");
        var response = await client.PostAsJsonAsync("/game/command", request);
        var body     = await response.Content.ReadAsStringAsync();
        var doc      = JsonDocument.Parse(body);

        Assert.True(doc.RootElement.TryGetProperty("serverHash", out _));
        Assert.True(doc.RootElement.TryGetProperty("fullState", out _));
    }

    [Fact]
    public async Task ExecuteCommand_UnknownCommandType_Returns400()
    {
        var state = _freshState;
        var hash  = StateHasher.Hash(state);

        var client = BuildClient();
        var token  = IssueTestToken();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var request  = new CommandRequest("NonExistentCommand", "{}", hash);
        var response = await client.PostAsJsonAsync("/game/command", request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task ExecuteCommand_WithoutToken_Returns401()
    {
        var client   = BuildClient();
        var request  = new CommandRequest("StartDungeonRun", """{"seed":1}""", "any");
        var response = await client.PostAsJsonAsync("/game/command", request);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
