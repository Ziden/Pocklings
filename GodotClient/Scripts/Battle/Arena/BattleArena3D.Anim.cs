using Godot;
using Pocklings.GameLogic.Models;

namespace Pocklings.GodotClient;

/// <summary>
/// Animation partial: tween-based attack, faint, lunge, shake and hit-flash.
/// HP bars are driven by <see cref="BattleLogEntry.ResultingHp"/> — the engine emits
/// the target's resulting HP directly, so no client-side shadow state is needed.
///
/// Timing budget per attack event (concurrent):
///   Lunge : 0.18 s forward + 0.22 s back  = 0.40 s total
///   Shake : 3 × 0.07 s + 0.06 s return   = 0.27 s total
///   ─ onDone fires when BOTH lunge + shake finish (~0.40 s) ─
/// Timing budget for faint (after attack completes):
///   Shrink to zero : 0.25 s
/// </summary>
public partial class BattleArena3D
{
    /// <summary>
    /// Attacker lunges toward the target; target shakes.  VFX (damage number +
    /// type particles) fire concurrently and do NOT block <paramref name="onDone"/>.
    /// HP bar updates once both animations settle.
    /// </summary>
    private void PlayAttackThenNotify(BattleLogEntry entry, Action onDone)
    {
        string attackerId = entry.ActorId;
        string targetId   = entry.TargetId!;
        bool heavyHit     = CombatVfxRenderer.IsHeavyHit(entry);

        bool lunge = false, shake = false;

        void CheckDone()
        {
            if (!lunge || !shake) return;
            if (entry.Damage > 0 && _tokens.TryGetValue(targetId, out var tgtTok))
                AnimateHpBar(tgtTok, entry.ResultingHp, tgtTok.MaxHp);  // Tokens.cs
            onDone();
        }

        if (_tokens.TryGetValue(attackerId, out var atk))
            LungeToken(
                atk,
                lungeDir: atk.IsEnemy ? -1f : 1f,
                heavyHit: heavyHit,
                onDone: () => { lunge = true; CheckDone(); });
        else
            lunge = true;

        if (_tokens.TryGetValue(targetId, out var tgt))
        {
            Color impactColor = new(1.00f, 0.54f, 0.20f);

            if (entry.MoveId != null)
                SpawnHitParticles(tgt.Home, impactColor);

            if (entry.Damage > 0)
            {
                SpawnImpactBurst(tgt.Home, impactColor, heavyHit);
                SpawnDamageNumber(tgt.Home, entry.Damage, entry.HitFlags);
                PunchCamera(positionKick: heavyHit ? 0.32f : 0.20f, fovKick: heavyHit ? 1.9f : 1.1f);
            }

            ShakeToken(tgt, heavyHit, onDone: () => { shake = true; CheckDone(); });
        }
        else
            shake = true;

        CheckDone(); // immediate path when both tokens are missing
    }

    /// <summary>
    /// Lightweight positional reaction for <see cref="BattleEventType.Move"/> entries.
    /// The arena does not use floor-grid coordinates, so this is a readable nudge
    /// animation that confirms movement happened without changing slot ownership.
    /// </summary>
    private void PlayMoveThenNotify(BattleLogEntry entry, Action onDone)
    {
        if (!_tokens.TryGetValue(entry.ActorId, out var tok) || !tok.IsAlive)
        {
            onDone();
            return;
        }

        if (!GodotObject.IsInstanceValid(tok.Visual))
        {
            onDone();
            return;
        }

        // Avoid stacking movement tweens over attack/faint tweens.
        if (tok.Visual.HasMeta("tweening"))
        {
            GetTree().CreateTimer(0.12).Timeout += onDone;
            return;
        }

        float dir = tok.IsEnemy ? -1f : 1f;
        var windup = tok.Home + new Vector3(-0.14f * dir, 0f, 0f);
        var shove = tok.Home + new Vector3(0.34f * dir, 0f, 0f);

        tok.Visual.SetMeta("tweening", true);
        var tween = CreateTween();
        tween.TweenProperty(tok.Visual, "position", windup, 0.05f)
            .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        tween.TweenProperty(tok.Visual, "position", shove, 0.09f)
            .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        tween.TweenProperty(tok.Visual, "position", tok.Home, 0.11f)
            .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.InOut);
        tween.TweenCallback(Callable.From(() =>
        {
            if (GodotObject.IsInstanceValid(tok.Visual))
            {
                tok.Visual.Position = tok.Home;
                tok.Visual.RemoveMeta("tweening");
            }
            onDone();
        }));
    }

    /// <summary>Briefly pops the token upward while fading and shrinking, then hides it.</summary>
    private void PlayFaintThenNotify(string instanceId, Action onDone)
    {
        if (!_tokens.TryGetValue(instanceId, out var tok))
        {
            onDone();
            return;
        }

        tok.IsAlive        = false;
        tok.Widget.Visible = false;

        // Quick flash-white → shrink + float up, all concurrent
        CombatVfxRenderer.FlashToken(tok.FlashMesh, flashDuration: 0.06f);

        var tween = CreateTween().SetParallel(true);

        // Shrink to near-zero
        tween.TweenProperty(tok.Visual, "scale", new Vector3(0.05f, 0.05f, 0.05f), 0.25f)
             .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        // Float slightly upward while shrinking for a "poof" feel
        tween.TweenProperty(tok.Visual, "position", tok.Home + new Vector3(0f, 0.6f, 0f), 0.25f)
             .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);

        // After parallel tweens finish, clean up and notify
        tween.Chain().TweenCallback(Callable.From(() =>
        {
            if (GodotObject.IsInstanceValid(tok.Visual))
            {
                tok.Visual.Visible  = false;
                tok.Visual.Scale    = Vector3.One;
                tok.Visual.Position = tok.Home;
            }
            onDone();
        }));
    }

    private void LungeToken(Token tok, float lungeDir, bool heavyHit, Action onDone)
    {
        if (!tok.IsAlive) { onDone(); return; }
        if (!GodotObject.IsInstanceValid(tok.Visual)) { onDone(); return; }
        float strikeDist = heavyHit ? 2.0f : 1.6f;
        float windupDist = heavyHit ? 0.24f : 0.16f;
        var windup = tok.Home + new Vector3(0f, 0f, -lungeDir * windupDist);
        var strike = tok.Home + new Vector3(0f, 0f, lungeDir * strikeDist);
        tok.Visual.SetMeta("tweening", true);

        var tween = CreateTween();
        tween.TweenProperty(tok.Visual, "position", windup, heavyHit ? 0.07f : 0.06f)
             .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        tween.TweenProperty(tok.Visual, "position", strike, heavyHit ? 0.15f : 0.17f)
             .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        tween.TweenProperty(tok.Visual, "position", tok.Home, heavyHit ? 0.20f : 0.22f)
             .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        tween.TweenCallback(Callable.From(() =>
        {
            if (GodotObject.IsInstanceValid(tok.Visual)) tok.Visual.RemoveMeta("tweening");
            onDone();
        }));
    }

    private void ShakeToken(Token tok, bool heavyHit, Action onDone)
    {
        if (!tok.IsAlive) { onDone(); return; }
        if (!GodotObject.IsInstanceValid(tok.Visual)) { onDone(); return; }
        tok.Visual.SetMeta("tweening", true);

        // Flash the target white on first frame of impact
        CombatVfxRenderer.FlashToken(tok.FlashMesh, flashDuration: heavyHit ? 0.08f : 0.05f);

        if (heavyHit)
        {
            var squash = CreateTween();
            squash.TweenProperty(tok.Visual, "scale", new Vector3(1.16f, 0.84f, 1.16f), 0.06f)
                .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
            squash.TweenProperty(tok.Visual, "scale", Vector3.One, 0.12f)
                .SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
        }

        float offsetAmt = heavyHit ? 0.42f : 0.28f;
        float beat      = heavyHit ? 0.06f : 0.07f;
        int shakeCount  = heavyHit ? 4 : 3;
        var tween = CreateTween();
        for (int i = 0; i < shakeCount; i++)
        {
            float offset = (i % 2 == 0) ? offsetAmt : -offsetAmt;
            tween.TweenProperty(tok.Visual, "position", tok.Home + new Vector3(offset, 0f, 0f), beat)
                 .SetTrans(Tween.TransitionType.Sine);
        }
        tween.TweenProperty(tok.Visual, "position", tok.Home, heavyHit ? 0.07f : 0.06f)
             .SetTrans(Tween.TransitionType.Quad);
        tween.TweenCallback(Callable.From(() =>
        {
            if (GodotObject.IsInstanceValid(tok.Visual))
            {
                tok.Visual.Scale = Vector3.One;
                tok.Visual.RemoveMeta("tweening");
            }
            onDone();
        }));
    }

    private void PunchCamera(float positionKick, float fovKick)
    {
        if (_cam == null) return;

        var basePos = _cam.Position;
        float baseFov = _cam.Fov;
        var dir = new Vector3(
            (float)GD.RandRange(-1.0, 1.0),
            (float)GD.RandRange(-0.22, 0.18),
            (float)GD.RandRange(-1.0, 1.0));
        if (dir.LengthSquared() < 0.001f)
            dir = Vector3.Forward;
        dir = dir.Normalized();

        var tween = CreateTween();
        tween.TweenProperty(_cam, "position", basePos + dir * positionKick, 0.04f)
             .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);
        tween.Parallel().TweenProperty(_cam, "fov", baseFov - fovKick, 0.04f)
             .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);
        tween.TweenProperty(_cam, "position", basePos, 0.11f)
             .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.InOut);
        tween.Parallel().TweenProperty(_cam, "fov", baseFov, 0.14f)
             .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
    }

}
