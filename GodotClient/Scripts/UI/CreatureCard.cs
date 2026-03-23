using Godot;
using Pocklings.GameLogic.Models;

namespace Pocklings.GodotClient;

/// <summary>
/// Reusable creature display card showing a live 3-D portrait, name, role tag,
/// HP bar, and status.
///
/// Bind a <see cref="CreatureInstance"/> to refresh all fields at once, or
/// use the individual setters for enemy preview cards (where you only have static data).
/// </summary>
public partial class CreatureCard : PanelContainer
{
    [Export(PropertyHint.Range, "1.0,2.0,0.01")]
    public float PortraitScaleMultiplier { get; set; } = 1.32f;

    [Export(PropertyHint.Range, "-0.5,0.5,0.01")]
    public float PortraitVerticalOffset { get; set; } = -0.06f;

    private Label?           _nameLabel;
    private Label?           _roleLabel;
    private ProgressBar?     _hpBar;
    private Label?           _statusLabel;
    private Node3D?          _monsterRoot;
    private Camera3D?        _camera;
    private DirectionalLight3D? _keyLight;
    private DirectionalLight3D? _fillLight;

    private string _loadedSpeciesId = "";

    public override void _Ready()
    {
        _nameLabel   = GetNodeOrNull<Label>("Margin/VBox/NameLabel");
        _roleLabel   = GetNodeOrNull<Label>("Margin/VBox/RoleLabel");
        _hpBar       = GetNodeOrNull<ProgressBar>("Margin/VBox/HpBar");
        _statusLabel = GetNodeOrNull<Label>("Margin/VBox/StatusLabel");

        _monsterRoot = GetNodeOrNull<Node3D>("Margin/VBox/Portrait/Viewport/MonsterRoot");
        _camera      = GetNodeOrNull<Camera3D>("Margin/VBox/Portrait/Viewport/Camera3D");
        _keyLight    = GetNodeOrNull<DirectionalLight3D>("Margin/VBox/Portrait/Viewport/KeyLight");
        _fillLight   = GetNodeOrNull<DirectionalLight3D>("Margin/VBox/Portrait/Viewport/FillLight");

        // Aim camera and lights regardless of which monster is loaded.
        if (_camera != null)
            _camera.LookAt(new Vector3(0f, -1.0f, 0f), Vector3.Up);

        if (_keyLight != null)
            _keyLight.RotationDegrees  = new Vector3(-45f,  45f, 0f);
        if (_fillLight != null)
            _fillLight.RotationDegrees = new Vector3(-20f, -120f, 0f);
    }

    /// <summary>Bind a live creature instance (shows HP + status).</summary>
    public void Bind(CreatureInstance creature, string roleTag = "")
    {
        SetDisplayName(creature.Nickname);
        SetRole(roleTag);
        if (_hpBar != null)
        {
            _hpBar.MaxValue = creature.MaxHp;
            _hpBar.Value    = creature.CurrentHp;
            _hpBar.Visible  = true;
        }
        SetStatus(creature.Status == StatusEffect.None ? "" : creature.Status.ToString());
        Modulate = creature.IsFainted ? new Color(0.5f, 0.5f, 0.5f, 0.7f) : Colors.White;

        LoadMonsterScene(creature);
    }

    /// <summary>Bind a static enemy preview (no HP, no status).</summary>
    public void BindPreview(string name, string roleTag, CreatureInstance? creature = null)
    {
        SetDisplayName(name);
        SetRole(roleTag);
        if (_hpBar != null) _hpBar.Visible = false;
        if (_statusLabel != null) _statusLabel.Text = "";
        if (creature != null) LoadMonsterScene(creature);
    }

    // ── Portrait ─────────────────────────────────────────────────────────────

    private void LoadMonsterScene(CreatureInstance creature)
    {
        if (_monsterRoot == null) return;
        if (_loadedSpeciesId == creature.SpeciesId) return;   // already loaded

        // Remove the previously loaded model.
        foreach (var child in _monsterRoot.GetChildren())
            child.QueueFree();
        _loadedSpeciesId = "";

        var visual = MonsterVisualCatalog.Resolve(creature);
        var packed = ResourceLoader.Load<PackedScene>(visual.ScenePath);
        if (packed == null)
        {
            GD.PushWarning($"CreatureCard: scene not found for '{creature.SpeciesId}' at {visual.ScenePath}");
            return;
        }

        var instance = packed.Instantiate<Node3D>();
        instance.Scale    = Vector3.One * (visual.Scale * PortraitScaleMultiplier);
        instance.Position = new Vector3(0f, visual.YOffset - 1.0f + PortraitVerticalOffset, 0f);
        _monsterRoot.AddChild(instance);
        _loadedSpeciesId = creature.SpeciesId;
    }

    public void SetDisplayName(string name)
    {
        if (_nameLabel != null) _nameLabel.Text = name;
    }

    public void SetRole(string role)
    {
        if (_roleLabel != null)
        {
            _roleLabel.Text    = role;
            _roleLabel.Visible = !string.IsNullOrEmpty(role);
        }
    }

    public void SetStatus(string status)
    {
        if (_statusLabel != null)
        {
            _statusLabel.Text    = status;
            _statusLabel.Visible = !string.IsNullOrEmpty(status);
        }
    }
}
