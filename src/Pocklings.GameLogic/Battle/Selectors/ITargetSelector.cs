using Pocklings.GameLogic.Models;

namespace Pocklings.GameLogic.Battle;

/// <summary>
/// Resolves a <see cref="GambitEffectTarget"/> into the concrete creature indices
/// that an effect should be applied to.
/// <para>
/// To add a new targeting strategy: implement this interface and register it.
/// Effect handlers never need to be opened.
/// </para>
/// </summary>
public interface ITargetSelector
{
    /// <summary>The target enum value this selector handles.</summary>
    GambitEffectTarget Target { get; }

    /// <summary>
    /// Returns the resolved target indices. May return empty lists when no valid
    /// target exists (e.g. <see cref="GambitEffectTarget.Target"/> with no live enemies).
    /// </summary>
    TargetResolution Resolve(TargetSelectorContext ctx);
}
