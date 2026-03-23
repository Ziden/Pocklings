using Godot;
using Pocklings.GameLogic.Models;

namespace Pocklings.GodotClient;

/// <summary>
/// Arena-local wrappers that delegate shared effects to <see cref="CombatVfxRenderer"/>.
/// </summary>
public partial class BattleArena3D
{
    private void SpawnDamageNumber(Vector3 worldPos, int damage, BattleHitFlags hitFlags)
        => CombatVfxRenderer.SpawnDamageNumber(this, worldPos, damage, hitFlags);

    private void SpawnHitParticles(Vector3 worldPos, Color color)
        => CombatVfxRenderer.SpawnHitParticles(this, worldPos, color);

    private void SpawnImpactBurst(Vector3 worldPos, Color color, bool heavyHit)
        => CombatVfxRenderer.SpawnImpactBurst(this, worldPos, color, heavyHit);
}
