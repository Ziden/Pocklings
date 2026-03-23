using Godot;
using Pocklings.GameLogic.Models;

namespace Pocklings.GodotClient;

/// <summary>
/// Camera partial: isometric follow-camera with smooth lerp on every step,
/// plus a zoom-in effect while dungeon combat is playing.
/// </summary>
public partial class DungeonWorld3D
{
    private const float CamHeight = 9f;
    private const float CamZBack = 9f; // South of player => looking north.
    private const float CamLookAheadZ = -3f; // Look-target slightly north of player.
    private const float NormalFov = 65f;
    private const float CombatFov = 52f;

    // Portrait mobile needs a taller/wider follow framing to preserve readability.
    private const float PortraitMobileCamHeight = 10.4f;
    private const float PortraitMobileCamZBack = 10.9f;
    private const float PortraitMobileLookAheadZ = -2.4f;
    private const float PortraitMobileNormalFov = 60f;
    private const float PortraitMobileCombatFov = 50f;

    private const float LerpTime = 0.12f;
    private const float ZoomTime = 0.35f;

    private GridPos _lastPlayerPos;
    private bool _inCombatZoom = false;

    /// <summary>
    /// Immediately snaps camera to the position above <paramref name="playerPos"/>.
    /// Called once in <see cref="_Ready"/> with <see cref="GridPos.Zero"/>;
    /// the first <see cref="Sync"/> call repositions to the actual player.
    /// </summary>
    internal void PositionCamera(GridPos playerPos)
    {
        if (_cam == null) return;

        var worldPlayer = GridToWorld(playerPos);
        _cam.Position = GetFollowCameraPosition(worldPlayer);
        _cam.LookAt(GetFollowLookTarget(worldPlayer), Vector3.Up);
        _cam.Fov = GetNormalFovForViewport();

        ConfigureSun(worldPlayer);
        MovePlayerLight(worldPlayer);
        _lastPlayerPos = playerPos;
    }

    private void ConfigureSun(Vector3 worldPlayer)
    {
        if (_sun == null) return;
        bool mobile = OS.HasFeature("mobile");
        _sun.RotationDegrees = new Vector3(-55f, 25f, 0f);
        _sun.LightColor = new Color(0.90f, 0.85f, 0.70f);
        _sun.LightEnergy = mobile ? 0.78f : 0.90f;
        _sun.ShadowEnabled = !mobile;
    }

    /// <summary>
    /// Smoothly lerps the camera to follow the player when they move.
    /// No-ops on combat zoom (camera is then controlled by <see cref="ZoomForCombat"/>).
    /// </summary>
    private void FollowPlayer(GridPos playerPos)
    {
        if (_cam == null || playerPos == _lastPlayerPos) return;

        var worldPlayer = GridToWorld(playerPos);
        var targetPos = GetFollowCameraPosition(worldPlayer);
        var targetLook = GetFollowLookTarget(worldPlayer);

        MovePlayerLight(worldPlayer);

        if (_inCombatZoom)
        {
            // During combat just snap; ZoomForCombat will reposition properly.
            _cam.Position = targetPos;
            _cam.LookAt(targetLook, Vector3.Up);
        }
        else
        {
            var tween = CreateTween().SetParallel(true);
            tween.TweenProperty(_cam, "position", targetPos, LerpTime)
                 .SetTrans(Tween.TransitionType.Quad)
                 .SetEase(Tween.EaseType.Out);
            tween.Chain().TweenCallback(Callable.From(() =>
            {
                if (_cam != null && GodotObject.IsInstanceValid(_cam))
                    _cam.LookAt(targetLook, Vector3.Up);
            }));
        }

        _lastPlayerPos = playerPos;
    }

    /// <summary>
    /// Pull camera toward the midpoint of attacker + defender while narrowing
    /// FOV to give a cinematic close-up feel during combat.
    /// </summary>
    internal void ZoomForCombat(Vector3 combatMidpoint)
    {
        if (_cam == null) return;
        _inCombatZoom = true;

        var targetPos = IsPortraitMobileViewport()
            ? combatMidpoint + new Vector3(0f, 6.7f, 6.0f)
            : combatMidpoint + new Vector3(0f, 6f, 5f);
        var tween = CreateTween().SetParallel(true);

        tween.TweenProperty(_cam, "position", targetPos, ZoomTime)
             .SetTrans(Tween.TransitionType.Quad)
             .SetEase(Tween.EaseType.InOut);
        tween.TweenProperty(_cam, "fov", GetCombatFovForViewport(), ZoomTime)
             .SetTrans(Tween.TransitionType.Quad)
             .SetEase(Tween.EaseType.Out);

        tween.Chain().TweenCallback(Callable.From(() =>
        {
            if (_cam != null && GodotObject.IsInstanceValid(_cam))
                _cam.LookAt(combatMidpoint, Vector3.Up);
        }));
    }

    /// <summary>
    /// Restores the camera to the normal isometric follow position above the player.
    /// </summary>
    internal void ZoomOut()
    {
        if (_cam == null) return;
        _inCombatZoom = false;

        var worldPlayer = GridToWorld(_lastPlayerPos);
        var targetPos = GetFollowCameraPosition(worldPlayer);
        var targetLook = GetFollowLookTarget(worldPlayer);

        var tween = CreateTween().SetParallel(true);
        tween.TweenProperty(_cam, "position", targetPos, ZoomTime)
             .SetTrans(Tween.TransitionType.Quad)
             .SetEase(Tween.EaseType.InOut);
        tween.TweenProperty(_cam, "fov", GetNormalFovForViewport(), ZoomTime)
             .SetTrans(Tween.TransitionType.Quad)
             .SetEase(Tween.EaseType.Out);

        tween.Chain().TweenCallback(Callable.From(() =>
        {
            if (_cam != null && GodotObject.IsInstanceValid(_cam))
                _cam.LookAt(targetLook, Vector3.Up);
        }));
    }

    internal void RefreshCameraForViewport()
    {
        if (_cam == null) return;

        _cam.Fov = _inCombatZoom ? GetCombatFovForViewport() : GetNormalFovForViewport();
        if (_inCombatZoom) return;

        var worldPlayer = GridToWorld(_lastPlayerPos);
        _cam.Position = GetFollowCameraPosition(worldPlayer);
        _cam.LookAt(GetFollowLookTarget(worldPlayer), Vector3.Up);
    }

    private bool IsPortraitMobileViewport()
    {
        if (!OS.HasFeature("mobile"))
            return false;

        var viewport = GetViewport();
        if (viewport == null)
            return false;

        Vector2 size = viewport.GetVisibleRect().Size;
        return size.Y > size.X;
    }

    private Vector3 GetFollowCameraPosition(Vector3 worldPlayer)
        => worldPlayer + new Vector3(0f, GetCamHeightForViewport(), GetCamBackForViewport());

    private Vector3 GetFollowLookTarget(Vector3 worldPlayer)
        => worldPlayer + new Vector3(0f, 0f, GetLookAheadForViewport());

    private float GetCamHeightForViewport()
        => IsPortraitMobileViewport() ? PortraitMobileCamHeight : CamHeight;

    private float GetCamBackForViewport()
        => IsPortraitMobileViewport() ? PortraitMobileCamZBack : CamZBack;

    private float GetLookAheadForViewport()
        => IsPortraitMobileViewport() ? PortraitMobileLookAheadZ : CamLookAheadZ;

    private float GetNormalFovForViewport()
        => IsPortraitMobileViewport() ? PortraitMobileNormalFov : NormalFov;

    private float GetCombatFovForViewport()
        => IsPortraitMobileViewport() ? PortraitMobileCombatFov : CombatFov;
}
