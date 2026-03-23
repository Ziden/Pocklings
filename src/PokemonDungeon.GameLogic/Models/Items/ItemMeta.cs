using System.Text.Json.Serialization;

namespace Pocklings.GameLogic.Models;

/// <summary>Target scope for a heal effect.</summary>
public enum HealTarget
{
    /// <summary>Heal the most-wounded alive party member.</summary>
    BestTarget,

    /// <summary>Heal every alive party member (does not revive fainted).</summary>
    AllAlive,
}

/// <summary>
/// Discriminated union that describes what an item <em>does</em>.
/// Serialised with a <c>"type"</c> discriminator field for polymorphic JSON.
/// </summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
[JsonDerivedType(typeof(HealMeta),       "Heal")]
[JsonDerivedType(typeof(GoldMeta),       "Gold")]
[JsonDerivedType(typeof(CureStatusMeta), "CureStatus")]
[JsonDerivedType(typeof(MysteryMeta),    "Mystery")]
public abstract record ItemMeta;

/// <summary>Heal one or more party members by <see cref="Magnitude"/> HP.</summary>
/// <param name="Target">Whether to heal only the best target or all alive members.</param>
/// <param name="Magnitude">
/// Amount of HP to restore.
/// <list type="bullet">
///   <item>When positive, heals by exactly this amount (used by shop items in <see cref="Commands.BuyItem"/>).</item>
///   <item>When 0 (floor-drop default), the pickup command applies a context-specific formula
///     (currently MaxHp÷5 via <see cref="Commands.MoveOnFloor"/>).</item>
/// </list>
/// </param>
public sealed record HealMeta(HealTarget Target, int Magnitude = 0) : ItemMeta;

/// <summary>
/// Grant <see cref="Amount"/> gold immediately on pickup.
/// Always set to a positive value by <see cref="ItemFactory.GoldCache"/>;
/// should not be zero on any live floor item.
/// </summary>
public sealed record GoldMeta(int Amount) : ItemMeta;

/// <summary>Clear all status conditions from every party member.</summary>
public sealed record CureStatusMeta() : ItemMeta;

/// <summary>
/// Unknown until collected; content is determined at pickup
/// by tile-coordinate parity (even = gold, odd = herb).
/// </summary>
public sealed record MysteryMeta() : ItemMeta;
