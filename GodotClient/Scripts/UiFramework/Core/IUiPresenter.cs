namespace Pocklings.GodotClient.UiFramework.Core;

/// <summary>
/// Presenter contract decoupled from engine concerns.
/// </summary>
public interface IUiPresenter<in TContext, in TIntent, out TState, out TEffect>
    where TState : IUiState
    where TEffect : class
{
    void Reset();
    TState BuildState(TContext context);
    TEffect? HandleIntent(TContext context, TIntent intent);
    void OnEffectFailed(string error);
}
