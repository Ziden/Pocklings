# UiFramework

Reusable UI layer intended to be portable across games.

## Structure
- `Core/`
  - `IUiState`: immutable state marker.
  - `IUiView<TState>`: render contract for thin views.
  - `IUiPresenter<TContext, TIntent, TState, TEffect>`: presenter contract.
  - `IUiEffectDispatcher<TEffect>`: effect dispatch abstraction.
- `Navigation/`
  - `IUiNavigationService`: route-based navigation abstraction.
  - `GodotSceneNavigationService`: Godot adapter implementation.
- `Theming/`
  - `UiDesignTokens`: tokenized spacing/color/typography resource.
- `Components/`
  - `IHeaderView`: shared header API.
  - `MobileScreenScaffold`: reusable mobile shell.

## Migration Pattern
1. Presenter builds immutable `UiState`.
2. Scene script forwards intents to presenter.
3. Scene script dispatches returned effect.
4. Scene script renders from `UiState` only.

Reference implementation:
- `Scripts/Presentation/Boot/*`
- `Scripts/Navigation/BootScene.cs`
- `Scripts/Presentation/Hub/*`
- `Scripts/Navigation/HubScene.cs`
- `Scripts/Presentation/Lobby/*`
- `Scripts/Navigation/LobbyScene.cs`
- `Scripts/Presentation/PartyManagement/*`
- `Scripts/Roster/PartyManagementScene.cs`
- `Scripts/Presentation/GridAssignment/*`
- `Scripts/Roster/GridAssignmentScene.cs`
- `Scripts/Presentation/QuickPrep/*`
- `Scripts/Roster/QuickPrepScene.cs`
- `Scripts/Presentation/PostFight/*`
- `Scripts/Battle/PostFightScene.cs`
