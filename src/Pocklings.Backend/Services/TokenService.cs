using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.Tokens;

namespace Pocklings.Backend.Services;

/// <summary>Issues and validates short-lived JWTs after PlayFab auth.</summary>
public sealed class TokenService
{
    private readonly IConfiguration _config;

    public TokenService(IConfiguration config)
    {
        _config = config;
    }

    public string IssueToken(string playFabId)
    {
        var key     = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(GetSecret()));
        var creds   = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer:   "pocklings-backend",
            audience: "pocklings-client",
            claims:   new[] { new Claim("playfab_id", playFabId) },
            expires:  DateTime.UtcNow.AddHours(2),
            signingCredentials: creds);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    public string ExtractPlayFabId(ClaimsPrincipal user)
        => user.FindFirstValue("playfab_id")
           ?? throw new UnauthorizedAccessException("Missing playfab_id claim.");

    private string GetSecret()
        => _config["Jwt:Secret"]
           ?? throw new InvalidOperationException("Jwt:Secret is not configured.");
}
