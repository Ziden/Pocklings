namespace Pocklings.GameLogic.Models;

/// <summary>
/// All possible non-volatile status conditions.
/// Behaviour for each value is centralised in <see cref="StatusEffectProperties"/>.
/// </summary>
public enum StatusEffect
{
    None,

    // ── Classic ──────────────────────────────────────────────────────────
    Burn,        // 1/8 MaxHp per round; halves physical attack
    Poison,      // 1/8 MaxHp per round                         (Fungus, Tar)
    Paralysis,   // 25 % skip; halves speed in turn order       (Volt, Pulse, Crystal)
    Sleep,       // Always skips for N turns                    (Dream, Mist, Bliss)
    Freeze,      // Always skips until thawed                   (Frostbite)

    // ── New ──────────────────────────────────────────────────────────────
    Confusion,   // 33 % skip – scrambled thoughts              (Trickster, Rift, Sand)
    Corroded,    // 1/6 MaxHp per round (worse than Poison)     (Tar, Fungus advanced)
    Terrified    // 50 % skip – paralysing fear                 (Fear, Umbral)
}
