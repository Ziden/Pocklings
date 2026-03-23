using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using PlayFab;
using Pocklings.Backend.Services;
using Pocklings.GameLogic.Commands;
using Pocklings.GameLogic.Services;

var builder = WebApplication.CreateBuilder(args);

// ── PlayFab SDK configuration ────────────────────────────────────────────────
PlayFabSettings.staticSettings.TitleId            = builder.Configuration["PlayFab:TitleId"]  ?? "YOUR_TITLE_ID";
PlayFabSettings.staticSettings.DeveloperSecretKey = builder.Configuration["PlayFab:SecretKey"] ?? "YOUR_SECRET_KEY";

// ── Services ──────────────────────────────────────────────────────────────────
builder.Services.AddControllers()
    .AddJsonOptions(opt =>
    {
        opt.JsonSerializerOptions.PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase;
        opt.JsonSerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter());
    });

// In Development, use the local-file backend so the game persists across runs
// without needing real PlayFab credentials.  Swap in the real PlayFabService for
// staging / production by setting ASPNETCORE_ENVIRONMENT=Production.
builder.Services.AddSingleton(PocklingGameRuntime.Default);
builder.Services.AddSingleton<IGameRuntime>(sp => sp.GetRequiredService<PocklingGameRuntime>());

if (builder.Environment.IsDevelopment())
    builder.Services.AddScoped<IPlayFabService, LocalFilePlayFabService>();
else
    builder.Services.AddScoped<IPlayFabService, PlayFabService>();

builder.Services.AddScoped<CommandDispatcher>();
builder.Services.AddScoped<BatchCommandDispatcher>();
builder.Services.AddSingleton<TokenService>();
builder.Services.AddHostedService<GameConfigStartupLoader>();

// ── JWT Authentication ─────────────────────────────────────────────────────────
var jwtSecret = builder.Configuration["Jwt:Secret"] ?? "dev-secret-key-change-in-production!!";
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer           = true,
            ValidateAudience         = true,
            ValidateLifetime         = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer              = "pocklings-backend",
            ValidAudience            = "pocklings-client",
            IssuerSigningKey         = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSecret))
        };
    });

builder.Services.AddAuthorization();
builder.Services.AddOpenApi();

var app = builder.Build();

if (app.Environment.IsDevelopment())
    app.MapOpenApi();

app.UseHttpsRedirection();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

app.Run();

// Make Program accessible to integration tests
public partial class Program { }
