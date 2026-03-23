# Pocklings

[![CI](https://github.com/Ziden/Pocklings/actions/workflows/dotnet.yml/badge.svg)](https://github.com/Ziden/Pocklings/actions/workflows/dotnet.yml)

Pocklings is a Godot 4.6 C# monster-collecting dungeon crawler with an auto-battle combat layer, a shared .NET game-logic core, and an ASP.NET backend for session and state management.

The project is split into small, testable layers so game rules, client flow, and presentation can evolve independently:

- `GodotClient/` - the Godot 4 client, scenes, UI, and in-game presentation code.
- `src/Pocklings.GameLogic/` - shared game rules, battle logic, dungeon generation, configs, and embedded data.
- `src/Pocklings.ClientSdk/` - the client-side API used by the Godot layer and tests.
- `src/Pocklings.Backend/` - the backend API, authentication, and persistence services.
- `tests/` - xUnit test projects for the shared libraries and backend.

## What It Includes

- A hub flow for party management, prep, lore, and species browsing.
- Dungeon exploration with floor generation, movement, stairs, and combat transitions.
- Auto-battle style encounters driven by commands, gambits, and rule-sheet logic.
- Optimistic client prediction with rollback when the backend disagrees.
- Data-driven content loaded from JSON under `src/Pocklings.GameLogic/Configs/DataBundle/`.
- Godot scene tests with GdUnit4 plus regular .NET unit tests.

## Requirements

- .NET 9 SDK
- Godot 4.6.1 Mono or a compatible Godot 4.6 C# build
- Windows is recommended for the bundled `run-godot-tests.bat` script
- Optional: PlayFab credentials if you want to run the backend in a production-like setup

## Getting Started

1. Restore the solution:

```bash
dotnet restore Pocklings.sln
```

2. Start the backend:

```bash
dotnet run --project src/Pocklings.Backend/Pocklings.Backend.csproj
```

3. Open the Godot project:

- Open `GodotClient/project.godot` in Godot.
- The main scene is `res://Scenes/Boot/BootScene.tscn`.
- If your backend URL is different from the default `GameManager.BackendBaseUrl`, update the AutoLoad `GameManager` node in the Godot editor. When using the bundled ASP.NET development profile, point it at the localhost URL that the backend prints, commonly `http://localhost:5106`.

4. Launch the game from the Godot editor.

By default, the backend runs in Development mode with local-file persistence, so you can try the game without real PlayFab credentials.

## Configuration

- `GodotClient/Scripts/Core/GameManager.cs` controls the backend base URL used by the client.
- `src/Pocklings.Backend/appsettings.json` contains JWT and PlayFab placeholders.
- `src/Pocklings.Backend/Properties/launchSettings.json` shows the local development URLs.
- `src/Pocklings.GameLogic/Configs/DataBundle/` contains the embedded game data.

## Testing

Current CI run: 352/352 .NET tests across 3 projects. The badge above reflects the live GitHub Actions state.

| Project | Tests |
| --- | ---: |
| `Pocklings.GameLogic.Tests` | 310 |
| `Pocklings.Backend.Tests` | 17 |
| `Pocklings.ClientSdk.Tests` | 25 |
| `Total` | 352 |

Run the shared .NET tests:

```bash
dotnet test tests/Pocklings.GameLogic.Tests/Pocklings.GameLogic.Tests.csproj
dotnet test tests/Pocklings.Backend.Tests/Pocklings.Backend.Tests.csproj
dotnet test tests/Pocklings.ClientSdk.Tests/Pocklings.ClientSdk.Tests.csproj
```

If you want to run the Godot client test project through `dotnet test`, make sure the `GODOT_BIN` environment variable is set first. The bundled batch file below does that for you on Windows.

Run the Godot scene tests on Windows:

```bash
run-godot-tests.bat
```

That script expects a Godot 4.6.1 Mono executable at the path configured inside the batch file. If you keep Godot somewhere else, update `GODOT_BIN` in the script before running it.

## Project Structure

- `GodotClient/Scenes/` - boot, hub, party, dungeon, battle, and support scenes.
- `GodotClient/Scripts/` - C# scripts for navigation, battle presentation, UI, and the game manager.
- `src/Pocklings.GameLogic/Commands/` - game actions such as dungeon movement, battle ticks, shop actions, and party management.
- `src/Pocklings.GameLogic/Battle/` - battle engine, registries, selectors, effects, and phases.
- `src/Pocklings.GameLogic/Models/` - core state models for creatures, parties, dungeons, items, and the hub.
- `src/Pocklings.Backend/Controllers/` - API endpoints for sessions and game actions.
- `tests/` - unit and integration-style coverage for the shared code and backend.

## Notes For Contributors

- The codebase is intentionally split between presentation and game rules. Try to keep scene code thin and move behavior into the shared logic layer when possible.
- Most game content is data-driven, so new species, gambits, floors, and shop data usually belong in the embedded config bundle rather than hard-coded in scene scripts.
- The Godot client uses an optimistic command flow. If you change command handling, check both the client-side prediction path and the backend confirmation path.

## Contributing

- Bug reports and pull requests are welcome.
- Please include tests when you change gameplay, backend behavior, or shared logic.
- If a change affects runtime flow, double-check the Godot scene path and the backend command path together.
