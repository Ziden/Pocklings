using Godot;

namespace Pocklings.GodotClient.UiFramework.Theming;

[GlobalClass]
public partial class UiDesignTokens : Resource
{
    [Export] public int SpacingXs { get; set; } = 4;
    [Export] public int SpacingSm { get; set; } = 8;
    [Export] public int SpacingMd { get; set; } = 12;
    [Export] public int SpacingLg { get; set; } = 16;

    [Export] public int FontSizeBody { get; set; } = 14;
    [Export] public int FontSizeTitle { get; set; } = 18;

    [Export] public Vector2 MinTouchTarget { get; set; } = new Vector2(44, 44);

    [Export] public Color TextPrimary { get; set; } = new Color(0.95f, 0.95f, 0.95f);
    [Export] public Color TextSecondary { get; set; } = new Color(0.75f, 0.75f, 0.75f);
    [Export] public Color Accent { get; set; } = new Color(0.35f, 0.75f, 1.0f);
}
