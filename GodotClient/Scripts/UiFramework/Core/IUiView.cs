namespace Pocklings.GodotClient.UiFramework.Core;

/// <summary>
/// Thin UI view contract: render from immutable state only.
/// </summary>
public interface IUiView<in TState> where TState : IUiState
{
    void Render(TState state);
}
