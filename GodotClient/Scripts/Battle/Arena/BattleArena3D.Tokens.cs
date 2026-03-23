using Godot;
using Pocklings.GameLogic.Models;

namespace Pocklings.GodotClient;

/// <summary>
/// Token-management partial: creates, updates, and destroys 3-D creature visuals
/// and 2-D HUD widgets that represent each creature on the field.
/// </summary>
public partial class BattleArena3D
{
    private void UpsertToken(CreatureInstance c, int slot, bool isEnemy)
    {
        var   home  = SlotPosition(slot, isEnemy);
        Color color = CombatVfxRenderer.GetCreatureColorMobileForest(c);

        if (!_tokens.TryGetValue(c.InstanceId, out var tok))
        {
            tok = CreateToken(c, color, home, isEnemy);
            _tokens[c.InstanceId] = tok;
        }

        tok.Home      = home;
        tok.IsEnemy   = isEnemy;
        tok.IsAlive   = !c.IsFainted;
        tok.MaxHp     = c.MaxHp;

        if (!tok.Visual.HasMeta("tweening"))
            tok.Visual.Position = home;

        if (tok.UsesFallbackTint && tok.FlashMesh?.MaterialOverride is StandardMaterial3D mat)
            mat.AlbedoColor = c.IsFainted ? color.Darkened(0.55f) : color;

        tok.Visual.Visible = !c.IsFainted;
        tok.Visual.Scale   = Vector3.One;

        tok.NameLbl.Text = c.Nickname;
        UpdateHpBar(tok, c.CurrentHp, c.MaxHp);
        UpdateEnergyBar(tok, c.CurrentEnergy, c.MaxEnergy);

        if (c.IsFainted) tok.Widget.Visible = false;
    }

    private void UpdateHpBar(Token tok, int hp, int maxHp)
    {
        tok.HpTween?.Kill();
        tok.HpTween = null;
        tok.HpFill.MaxValue    = maxHp;
        tok.HpFill.Value       = hp;
        tok.HpFill.AddThemeStyleboxOverride("fill", CombatVfxRenderer.HpBarFillStyle(hp, maxHp));
        tok.HpValueLbl.Text    = $"{hp}/{maxHp}";
    }

    private static void UpdateEnergyBar(Token tok, int energy, int maxEnergy)
    {
        tok.EnergyFill.MaxValue    = maxEnergy;
        tok.EnergyFill.Value       = energy;
        tok.EnergyValueLbl.Text    = $"{energy}/{maxEnergy}";
    }

    private void AnimateHpBar(Token tok, int hp, int maxHp)
    {
        tok.HpTween?.Kill();
        tok.HpFill.MaxValue = maxHp;
        tok.HpFill.AddThemeStyleboxOverride("fill", CombatVfxRenderer.HpBarFillStyle(hp, maxHp));
        tok.HpValueLbl.Text = $"{hp}/{maxHp}";
        tok.HpTween = tok.HpFill.CreateTween();
        tok.HpTween.TweenProperty(tok.HpFill, "value", (double)hp, 0.20f)
            .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
    }

    private Token CreateToken(CreatureInstance c, Color color, Vector3 home, bool isEnemy)
    {
        var visual = new Node3D
        {
            Name     = $"{c.InstanceId}_Visual",
            Position = home
        };
        AddChild(visual);

        MeshInstance3D? flashMesh = null;
        bool usesFallbackTint = false;

        var visualInfo = MonsterVisualCatalog.Resolve(c);
        if (!TryAttachMonsterScene(visual, visualInfo, isEnemy, color, out flashMesh))
        {
            usesFallbackTint = true;
            var fallback = new MeshInstance3D
            {
                Mesh             = new CapsuleMesh { Height = 1.4f, Radius = 0.38f },
                MaterialOverride = new StandardMaterial3D { AlbedoColor = color },
            };
            if (isEnemy)
                fallback.RotationDegrees = new Vector3(0f, 180f, 0f);
            visual.AddChild(fallback);
            flashMesh = fallback;
        }

        flashMesh ??= CombatVfxRenderer.FindFirstMeshInstance3D(visual);

        var (widget, hpFill, energyFill, nameLbl, hpValueLbl, energyValueLbl) = CombatVfxRenderer.CreateTokenWidget(c.Nickname);
        _hud!.AddChild(widget);

        return new Token
        {
            Visual           = visual,
            FlashMesh        = flashMesh,
            UsesFallbackTint = usesFallbackTint,
            Home             = home,
            IsEnemy          = isEnemy,
            MaxHp            = c.MaxHp,
            MaxEnergy        = c.MaxEnergy,
            Widget           = widget,
            HpFill           = hpFill,
            EnergyFill       = energyFill,
            NameLbl          = nameLbl,
            HpValueLbl       = hpValueLbl,
            EnergyValueLbl   = energyValueLbl,
        };
    }

    private bool TryAttachMonsterScene(
        Node3D visual,
        MonsterVisualInfo info,
        bool isEnemy,
        Color color,
        out MeshInstance3D? flashMesh)
    {
        flashMesh = null;

        var packed = CombatVfxRenderer.LoadMonsterScene(info.ScenePath);
        if (packed == null)
            return false;

        var inst = packed.Instantiate();
        if (inst is not Node3D model)
        {
            inst.QueueFree();
            return false;
        }

        model.Scale    = Vector3.One * info.Scale;
        model.Position = new Vector3(0f, info.YOffset, 0f);
        if (isEnemy)
            model.RotationDegrees = new Vector3(0f, 180f, 0f);

        CombatVfxRenderer.ApplyCreaturePaletteGrade(model, color);
        visual.AddChild(model);
        flashMesh = CombatVfxRenderer.FindFirstMeshInstance3D(model);
        return true;
    }

    private static Vector3 SlotPosition(int slot, bool isEnemy)
    {
        // Slot 0 = leader (front, center)
        // Slots 1-3 = followers (back row: left, center, right)
        int   row = slot == Party.LeaderSlot ? 0 : 1;
        float x   = slot == Party.LeaderSlot ? 0f : (slot - 2) * ColSpacing;
        float z   = isEnemy
            ? EnemyFrontZ  + row * RowSpacing
            : PlayerFrontZ - row * RowSpacing;
        return new Vector3(x, TokenY, z);
    }

}
