using Godot;
using Pocklings.GodotClient.UiFramework.Components;

namespace Pocklings.GodotClient;

/// <summary>
/// Reusable header bar: title + optional back button + right-side slot (gold, floor, etc.).
/// Usage:
///   var header = GetNode&lt;ScreenHeader&gt;("Header");
///   header.Title = "Hub";
///   header.ShowBack(() =&gt; SceneNavigator.Go(GetTree(), SceneNavigator.Hub));
///   header.SetRightText("Gold: 120");
/// </summary>
public partial class ScreenHeader : PanelContainer, IHeaderView
{
    private Label?  _titleLabel;
    private Button? _backButton;
    private Label?  _rightLabel;

    public override void _Ready()
    {
        _titleLabel = GetNodeOrNull<Label>("MarginContainer/HBox/TitleLabel");
        _backButton = GetNodeOrNull<Button>("MarginContainer/HBox/BackButton");

        // Create a right-side label in the RightSlot at runtime
        var rightSlot = GetNodeOrNull<HBoxContainer>("MarginContainer/HBox/RightSlot");
        if (rightSlot != null)
        {
            _rightLabel = new Label();
            _rightLabel.HorizontalAlignment = HorizontalAlignment.Right;
            rightSlot.AddChild(_rightLabel);
        }
    }

    /// <summary>Screen title displayed in the center.</summary>
    public string Title
    {
        set { if (_titleLabel != null) _titleLabel.Text = value; }
    }

    /// <summary>Shows the back button and wires its action.</summary>
    public void ShowBack(Action onPressed, string label = "< Back")
    {
        if (_backButton == null) return;
        _backButton.Visible = true;
        _backButton.Text    = label;
        // Disconnect any previous listener before adding a new one.
        if (_lastBackAction != null)
            _backButton.Pressed -= _lastBackAction;
        _lastBackAction = onPressed;
        _backButton.Pressed += _lastBackAction;
    }

    public void HideBack()
    {
        if (_backButton == null) return;
        _backButton.Visible = false;
    }

    /// <summary>Sets free-form text in the right slot (e.g. "Gold: 120  Floor 3").</summary>
    public void SetRightText(string text)
    {
        if (_rightLabel != null) _rightLabel.Text = text;
    }

    private Action? _lastBackAction;
}
