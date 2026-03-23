using Pocklings.GameLogic.Battle;
using Pocklings.GameLogic.Models;

namespace Pocklings.GameLogic.Services;

/// <summary>
/// Resolves a <see cref="GambitEffectTarget"/> to the correct
/// <see cref="ITargetSelector"/> and delegates target resolution.
/// </summary>
public interface ITargetSelectorRegistry
{
    /// <summary>Returns <c>true</c> when a selector is registered for <paramref name="target"/>.</summary>
    bool CanResolve(GambitEffectTarget target);

    /// <summary>
    /// Resolves target indices. Falls back to <see cref="TargetResolution.Empty"/> for unknown values.
    /// </summary>
    TargetResolution Resolve(GambitEffectTarget target, TargetSelectorContext ctx);
}
