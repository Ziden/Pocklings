using Godot;

namespace Pocklings.GodotClient;

/// <summary>
/// Lightweight floating HUD badge shown above each creature token (both arena and dungeon).
/// The scene (TokenWidget.tscn) is the single place to tweak the layout visually.
/// C# callers update values through <see cref="SetHp"/> / <see cref="SetEnergy"/>.
/// </summary>
public partial class TokenWidget : Control
{
    public Label        NameLbl        { get; private set; } = null!;
    public ProgressBar  HpBar          { get; private set; } = null!;
    public Label        HpValueLbl     { get; private set; } = null!;
    public ProgressBar  EnergyBar      { get; private set; } = null!;
    public Label        EnergyValueLbl { get; private set; } = null!;

    public override void _Ready() => ResolveNodes();

    /// <summary>
    /// Looks up child nodes by name. Called automatically in <see cref="_Ready"/> and
    /// also called by <see cref="CombatVfxRenderer.CreateTokenWidget"/> before the node
    /// is added to the tree so callers can write to the nodes immediately after Instantiate.
    /// </summary>
    public void ResolveNodes()
    {
        NameLbl        = GetNode<Label>       ("NameLbl");
        HpBar          = GetNode<ProgressBar> ("HpBar");
        HpValueLbl     = GetNode<Label>       ("HpValueLbl");
        EnergyBar      = GetNode<ProgressBar> ("EnergyBar");
        EnergyValueLbl = GetNode<Label>       ("EnergyValueLbl");
    }

    public void SetHp(int hp, int maxHp)
    {
        HpBar.MaxValue = maxHp;
        HpBar.Value    = hp;
        HpValueLbl.Text = $"{hp}/{maxHp}";
        HpBar.AddThemeStyleboxOverride("fill", CombatVfxRenderer.HpBarFillStyle(hp, maxHp));
    }

    public void SetEnergy(int energy, int maxEnergy)
    {
        EnergyBar.MaxValue = maxEnergy;
        EnergyBar.Value    = energy;
        EnergyValueLbl.Text = $"{energy}/{maxEnergy}";
    }
}
