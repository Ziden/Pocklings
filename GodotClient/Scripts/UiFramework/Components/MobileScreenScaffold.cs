using Godot;
using Pocklings.GodotClient.UiFramework.Theming;

namespace Pocklings.GodotClient.UiFramework.Components;

/// <summary>
/// Reusable mobile-first screen shell with header, scroll content, and bottom action bar.
/// </summary>
public partial class MobileScreenScaffold : Control
{
    [Export] public UiDesignTokens? Tokens { get; set; }

    public ScreenHeader? Header => GetNodeOrNull<ScreenHeader>("SafeArea/Root/Header");
    public VBoxContainer? ContentRoot => GetNodeOrNull<VBoxContainer>("SafeArea/Root/ContentScroll/ContentPadding/ContentRoot");
    public Label? StatusLabel => GetNodeOrNull<Label>("SafeArea/Root/BottomBar/BottomPadding/BottomRow/StatusLabel");
    public Button? PrimaryButton => GetNodeOrNull<Button>("SafeArea/Root/BottomBar/BottomPadding/BottomRow/PrimaryButton");

    public override void _Ready()
    {
        ApplyTokens();
    }

    private void ApplyTokens()
    {
        if (Tokens == null) return;

        var safeArea = GetNodeOrNull<MarginContainer>("SafeArea");
        if (safeArea != null)
        {
            safeArea.AddThemeConstantOverride("margin_left", Tokens.SpacingLg);
            safeArea.AddThemeConstantOverride("margin_top", Tokens.SpacingMd);
            safeArea.AddThemeConstantOverride("margin_right", Tokens.SpacingLg);
            safeArea.AddThemeConstantOverride("margin_bottom", Tokens.SpacingMd);
        }

        if (PrimaryButton != null)
            PrimaryButton.CustomMinimumSize = new Vector2(160, Tokens.MinTouchTarget.Y);
    }
}
