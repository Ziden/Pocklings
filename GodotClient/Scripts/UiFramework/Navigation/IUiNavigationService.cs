namespace Pocklings.GodotClient.UiFramework.Navigation;

/// <summary>
/// Generic navigation abstraction for UI flows.
/// </summary>
public interface IUiNavigationService
{
    bool TryGoTo(string routeId);
}
