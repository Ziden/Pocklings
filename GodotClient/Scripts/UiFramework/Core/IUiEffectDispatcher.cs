using System.Threading.Tasks;

namespace Pocklings.GodotClient.UiFramework.Core;

/// <summary>
/// Dispatches presenter effects to application services.
/// </summary>
public interface IUiEffectDispatcher<in TEffect>
{
    Task DispatchAsync(TEffect effect);
}
