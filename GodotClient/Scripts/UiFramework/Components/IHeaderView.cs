using System;

namespace Pocklings.GodotClient.UiFramework.Components;

/// <summary>
/// Reusable contract for top app bars.
/// </summary>
public interface IHeaderView
{
    string Title { set; }
    void ShowBack(Action onPressed, string label = "< Back");
    void HideBack();
    void SetRightText(string text);
}
