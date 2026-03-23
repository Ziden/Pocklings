using Pocklings.GameLogic.Battle;
using Pocklings.GameLogic.Core;
using Pocklings.GameLogic.Events;
using Pocklings.GameLogic.Models;
using Pocklings.GameLogic.Services;

namespace Pocklings.GameLogic.Commands;

/// <summary>
/// Mystery-Dungeon floor movement. Per-tick order matches the design doc:
///   1. Allies Move   — leader moves, followers chain-follow.
///   2. Player + Allies take turns in party order (trigger gambits if adjacent to an enemy).
///   3. Enemy Moves + takes turn.
///   4. Hazards take turn — status ticks fire every step, not just on combat steps.
/// </summary>
public sealed record MoveOnFloor(MoveDir Direction, string PlayerId = "player") : IGameCommand
{
    public IReadOnlySet<Type> RequiredData { get; } =
        new HashSet<Type>
        {
            typeof(DungeonRun),
            typeof(Party),
            typeof(DungeonFloorMap),
            typeof(PlayerState),
        };

    public CommandOutcome Execute(IGameData data, IGameLogic logic, IGameConfigs configs)
    {
        var run   = data.Get<DungeonRun>();
        var map   = data.Get<DungeonFloorMap>();
        var party = data.Get<Party>();

        if (!run.IsActive)
            throw new InvalidOperationException("No active dungeon run.");

        var leader = party.GetSlot(Party.LeaderSlot)
            ?? throw new InvalidOperationException("Party leader is missing.");

        var events        = new List<IDomainEvent>();
        var allFrames     = new List<RoundFrame>();
        var rng           = new DeterministicRng(run.RngSeed, run.RngCounter);
        var playerMembers = party.Members.ToList();
        var enemyMembers  = map.EnemyParty.Members.ToList();
        var positions     = new Dictionary<string, GridPos>(map.EntityPositions);
        var engagedEnemyTargets = new Dictionary<string, int>();

        var currentLeaderPos = map.GetEntityPositionOr(leader.InstanceId, map.SpawnPos);
        var targetPos        = currentLeaderPos.Step(Direction);
        bool playerMoved     = false;

        // Authored test maps may only seed enemy positions. Make sure the live party
        // is still represented so movement/combat logic can resolve the leader.
        foreach (var member in playerMembers)
        {
            if (!member.IsFainted && !positions.ContainsKey(member.InstanceId))
                positions[member.InstanceId] = currentLeaderPos;
        }

        bool enemyAtTarget = enemyMembers.Any(e =>
            !e.IsFainted &&
            positions.TryGetValue(e.InstanceId, out var ep) && ep == targetPos);

        if (map.IsWalkable(targetPos) && !enemyAtTarget)
        {
            // ── 1a. Leader walks into an empty tile ───────────────────────────────
            positions[leader.InstanceId] = targetPos;
            playerMoved = true;

            // Chain-follow: each follower steps into the tile the previous member vacated.
            // The chain stops as soon as chainFrom reaches targetPos — this handles the case
            // where the leader moves backward into the line (e.g. swaps with slot-1 only)
            // without cascading the displacement all the way through the rest of the party.
            GridPos chainFrom = currentLeaderPos;
            for (int slot = 1; slot < Party.TotalSlots; slot++)
            {
                var follower = party.GetSlot(slot);
                if (follower == null || follower.IsFainted) continue;
                var prevPos = map.GetEntityPositionOr(follower.InstanceId, chainFrom);
                bool enemyAtChain = enemyMembers.Any(e =>
                    !e.IsFainted &&
                    positions.TryGetValue(e.InstanceId, out var ep2) && ep2 == chainFrom);
                if (!enemyAtChain)
                    positions[follower.InstanceId] = chainFrom;
                chainFrom = prevPos;
                // Once the chain has consumed the tile the leader just vacated for, any
                // further followers are not part of the displaced segment — stop here.
                if (chainFrom == targetPos) break;
            }

            if (map.HasStairs(targetPos))
                events.Add(new StairsReached(run.CurrentFloor));

            var item = map.ItemAt(targetPos);
            if (item is not null)
                map = ApplyFloorItem(item, map, run, data, events);
        }
        // ── 1b. Bump into wall or monster — leader stays, turn still runs ────────
        // (A bump into a monster will be resolved as an attack in step 2 below,
        //  since the leader is adjacent. A wall bump just advances the turn.)
        

        // ── 2. Player + Allies take turns in party order ────────────────────────────
        for (int slot = 0; slot < Party.TotalSlots; slot++)
        {
            var member = party.GetSlot(slot);
            if (member == null) continue;
            int memberIdx = playerMembers.FindIndex(
                c => c.InstanceId == member.InstanceId && !c.IsFainted);
            if (memberIdx < 0) continue;
            if (!positions.TryGetValue(member.InstanceId, out var memberPos)) continue;

            int adjEnemyIdx = enemyMembers.FindIndex(e =>
                !e.IsFainted &&
                positions.TryGetValue(e.InstanceId, out var ep) &&
                memberPos.ManhattanTo(ep) <= 1);

            if (adjEnemyIdx >= 0)
            {
                engagedEnemyTargets.TryAdd(enemyMembers[adjEnemyIdx].InstanceId, memberIdx);
                allFrames.AddRange(BattleEngine.ResolveOneTurn(
                    memberIdx, true, playerMembers, enemyMembers, adjEnemyIdx, rng, positions));
            }
        }

        // ── 3. Enemy actions ──────────────────────────────────────────────────────
        var playerThreatPositions = playerMembers
            .Where(p => !p.IsFainted && positions.ContainsKey(p.InstanceId))
            .Select(p => positions[p.InstanceId])
            .Distinct()
            .ToList();
        if (playerThreatPositions.Count == 0)
            playerThreatPositions.Add(currentLeaderPos);

        for (int i = 0; i < enemyMembers.Count; i++)
        {
            var enemy = enemyMembers[i];
            if (enemy.IsFainted) continue;
            if (!positions.TryGetValue(enemy.InstanceId, out var enemyPos)) continue;

            int adjPlayerIdx = -1;
            if (engagedEnemyTargets.TryGetValue(enemy.InstanceId, out var engagedPlayerIdx)
                && engagedPlayerIdx >= 0
                && engagedPlayerIdx < playerMembers.Count
                && !playerMembers[engagedPlayerIdx].IsFainted)
            {
                adjPlayerIdx = engagedPlayerIdx;
            }
            else
            {
                adjPlayerIdx = playerMembers.FindIndex(p =>
                    !p.IsFainted &&
                    positions.TryGetValue(p.InstanceId, out var pp) &&
                    enemyPos.ManhattanTo(pp) <= 1);
            }

            if (adjPlayerIdx >= 0)
                allFrames.AddRange(BattleEngine.ResolveOneTurn(
                    i, false, playerMembers, enemyMembers, adjPlayerIdx, rng, positions));
            else
                positions[enemy.InstanceId] = StepToward(
                    enemyPos, playerThreatPositions, map, enemy.InstanceId, positions);
        }

        // ── 4. Hazards take turn — status ticks every step regardless of combat ────────
        var statusLog = new List<BattleLogEntry>();
        BattleEngine.ApplyEndOfRoundStatus(playerMembers, statusLog);
        BattleEngine.ApplyEndOfRoundStatus(enemyMembers, statusLog);
        if (statusLog.Count > 0)
        {
            var action = statusLog.Where(e => e.EventType != BattleEventType.Fainted).ToList();
            var faints = statusLog.Where(e => e.EventType == BattleEventType.Fainted).ToList();
            if (action.Count > 0) allFrames.Add(new RoundFrame(action));
            if (faints.Count > 0) allFrames.Add(new RoundFrame(faints));
        }

        // ── 5. Remove fainted entities from the floor ──────────────────────────────
        var defeatedEnemyIds = enemyMembers
            .Where(e => e.IsFainted)
            .Select(e => e.InstanceId)
            .ToList();
        foreach (var id in defeatedEnemyIds)
        {
            positions.Remove(id);
            events.Add(new EnemyDefeatedOnFloor(id));
        }
        foreach (var p in playerMembers.Where(p => p.IsFainted))
            positions.Remove(p.InstanceId);

        // ── 5b. Regen 1 energy per live player member on a walk step (not on attack turns) ──
        if (playerMoved)
        {
            for (int i = 0; i < playerMembers.Count; i++)
            {
                var m = playerMembers[i];
                if (!m.IsFainted && m.CurrentEnergy < m.MaxEnergy)
                    playerMembers[i] = m with { CurrentEnergy = m.CurrentEnergy + 1 };
            }
        }

        // ── 6. Build updated state ────────────────────────────────────────────────
        var newEnemyIds   = map.EnemyInstanceIds.Where(id => !defeatedEnemyIds.Contains(id)).ToList();
        var newEnemyParty = map.EnemyParty.WithMembers(
            enemyMembers.Where(e => !e.IsFainted).ToList());
        var newPlayerParty = party.WithMembers(playerMembers);

        var woundedIds = enemyMembers
            .Where(e => !e.IsFainted && e.MaxHp > 0 && e.CurrentHp * 4 <= e.MaxHp)
            .Select(e => e.InstanceId)
            .ToHashSet();

        // ── 7. Capture: wounded enemy defeated while bond-hook condition is met ──────
        var killedWoundedSet = defeatedEnemyIds
            .Where(id => map.WoundedEnemyIds.Contains(id))
            .ToHashSet();
        var speciesCatalog = configs.Get<ISpeciesCatalog>();
        var starterLogic   = logic.Get<IStarterLogic>();

        foreach (var enemy in enemyMembers.Where(e => killedWoundedSet.Contains(e.InstanceId)))
        {
            if (!speciesCatalog.TryGet(enemy.SpeciesId, out var def) || def is null)
                continue;

            if (!BondHookEvaluator.IsMet(def.BondHook, enemy, playerMembers, newPlayerParty, positions, allFrames))
                continue;

            if (newPlayerParty.Members.Count >= Party.TotalSlots)
                continue; // party full — capture opportunity missed

            var captured   = starterLogic.CreateCreature(enemy.SpeciesId, configs, newPlayerParty.Members.Count);
            newPlayerParty = Party.FromMembers(newPlayerParty.Members.Append(captured).ToList());
            events.Add(new CaptureSucceeded(enemy.SpeciesId, captured.Nickname));
            break; // at most one capture per tick
        }

        // ── 8. Check win/lose ────────────────────────────────────────────────────────
        RunStatus newStatus = run.Status;
        if (newPlayerParty.IsWiped)
        {
            newStatus = RunStatus.Lost;
            allFrames.Add(new RoundFrame([new BattleLogEntry(
                BattleEventType.RunLost, "system", null, null, 0,
                "Your party has been defeated!")]));
        }
        else if (defeatedEnemyIds.Count > 0 && newEnemyIds.Count == 0)
        {
            allFrames.Add(new RoundFrame([new BattleLogEntry(
                BattleEventType.WaveCleared, "system", null, null, 0, "Floor cleared!")]));
        }

        // Keep floor-combat deterministic even when the encounter had no random
        // branches. This preserves the "one tick = one RNG advancement" contract
        // expected by the floor movement tests.
        if (allFrames.Count > 0 && rng.Counter == run.RngCounter)
            rng.Next();

        var roundLog   = allFrames.SelectMany(f => f.Entries).ToList();
        var newFullLog = map.FullLog.Concat(roundLog).TakeLast(200).ToList();

        var updatedMap = map with
        {
            EntityPositions         = positions,
            EnemyInstanceIds        = newEnemyIds,
            EnemyParty              = newEnemyParty,
            LastRoundLog            = roundLog,
            FullLog                 = newFullLog,
            WoundedEnemyIds         = woundedIds,
            PrimaryPlayerInstanceId = leader.InstanceId,
        };
        var updatedRun = run with
        {
            Status     = newStatus,
            RngCounter = rng.Counter,
        };

        data.Set(newPlayerParty);
        data.Set(updatedRun);
        data.Set(updatedMap);

        // ── 8. Fire events ─────────────────────────────────────────────────────────
        // FloorTickCompleted fires when a floor tick actually progresses the board
        // state (movement or combat) so the client can chain held-key movement.
        if (playerMoved || allFrames.Count > 0)
            events.Insert(0, new FloorTickCompleted(allFrames));
        if (playerMoved)
            events.Add(new PlayerMoved(PlayerId, currentLeaderPos, targetPos));

        return new CommandOutcome(data, events);
    }

    private static GridPos StepToward(
        GridPos enemyPos,
        IReadOnlyList<GridPos> threats,
        DungeonFloorMap map,
        string selfId,
        IReadOnlyDictionary<string, GridPos> positions)
    {
        var nearest = threats
            .OrderBy(t => t.ManhattanTo(enemyPos))
            .FirstOrDefault();

        if (enemyPos.ManhattanTo(nearest) > 8)
            return enemyPos;

        int dx = nearest.X - enemyPos.X;
        int dy = nearest.Y - enemyPos.Y;

        var candidates = new List<GridPos>();

        if (Math.Abs(dx) >= Math.Abs(dy))
        {
            if (dx != 0)
                candidates.Add(new GridPos(enemyPos.X + Math.Sign(dx), enemyPos.Y));
            if (dy != 0)
                candidates.Add(new GridPos(enemyPos.X, enemyPos.Y + Math.Sign(dy)));
        }
        else
        {
            if (dy != 0)
                candidates.Add(new GridPos(enemyPos.X, enemyPos.Y + Math.Sign(dy)));
            if (dx != 0)
                candidates.Add(new GridPos(enemyPos.X + Math.Sign(dx), enemyPos.Y));
        }

        foreach (var c in candidates)
        {
            if (!map.IsWalkable(c))
                continue;

            bool blocked = positions.Any(kv => kv.Key != selfId && kv.Value == c);

            if (!blocked)
                return c;
        }

        return enemyPos;
    }

    private static DungeonFloorMap ApplyFloorItem(
        FloorItem item,
        DungeonFloorMap map,
        DungeonRun run,
        IGameData data,
        List<IDomainEvent> events)
    {
        map = map with { Items = map.Items.Where(i => i.Id != item.Id).ToList() };

        switch (item.Definition.Meta)
        {
            case GoldMeta g:
                GrantGold(g.Amount, data, events);
                break;

            case HealMeta:
                // Magnitude=0 on floor drops uses the herb formula (MaxHp÷5).
                // Positive magnitude would respect the fixed amount (future extensibility).
                GrantHerb(data, events);
                break;

            case MysteryMeta:
                // Content is intentionally withheld from the player; resolved here
                // deterministically by tile-coordinate parity.
                if ((item.Pos.X + item.Pos.Y) % 2 == 0)
                    GrantGold(25 + run.CurrentFloor * 5, data, events);
                else
                    GrantHerb(data, events);
                break;

            default:
                throw new InvalidOperationException(
                    $"Floor item '{item.Id}' has unhandled meta type '{item.Definition.Meta.GetType().Name}'. " +
                    "Add a case to MoveOnFloor.ApplyFloorItem.");
        }

        return map;
    }

    private static void GrantGold(int amount, IGameData data, List<IDomainEvent> events)
    {
        var player = data.Get<PlayerState>();
        data.Set(player with { Gold = player.Gold + amount });
        events.Add(new GoldCachePickedUp(amount));
    }

    private static void GrantHerb(IGameData data, List<IDomainEvent> events)
    {
        var party = data.Get<Party>();
        var weakest = party.Members
            .Where(c => !c.IsFainted)
            .OrderBy(c => (double)c.CurrentHp / c.MaxHp)
            .FirstOrDefault();
        if (weakest is null)
            return;

        int heal = Math.Max(1, weakest.MaxHp / 5);
        data.Set(party.WithMembers(
            new[] { weakest with { CurrentHp = Math.Min(weakest.MaxHp, weakest.CurrentHp + heal) } }));
        events.Add(new HealingHerbPickedUp(weakest.Nickname, heal));
    }
}
