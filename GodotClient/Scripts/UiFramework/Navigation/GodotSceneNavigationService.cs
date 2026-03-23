using Godot;
using Pocklings.GodotClient;
using System.Collections.Generic;

namespace Pocklings.GodotClient.UiFramework.Navigation;

/// <summary>
/// Godot adapter for route-based navigation.
/// </summary>
public sealed class GodotSceneNavigationService : IUiNavigationService
{
    private readonly SceneTree _sceneTree;
    private readonly IReadOnlyDictionary<string, string> _routeToScenePath;

    public GodotSceneNavigationService(SceneTree sceneTree, IReadOnlyDictionary<string, string> routeToScenePath)
    {
        _sceneTree = sceneTree;
        _routeToScenePath = routeToScenePath;
    }

    public bool TryGoTo(string routeId)
    {
        if (!_routeToScenePath.TryGetValue(routeId, out var path))
        {
            GD.PrintErr($"[Nav] Unknown route id: '{routeId}'.");
            return false;
        }

        return SceneNavigator.Go(_sceneTree, path) == Error.Ok;
    }
}
