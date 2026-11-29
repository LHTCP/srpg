using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// 12차 테스트: 전장의 안개(설정, 기본 끔).
/// 가시 칸 계산(시야 거리, 지형 사선, 진영 공유, 승리 조건 칸), 마지막으로 본 위치 기억과 스냅숏 복원,
/// 보이지 않는 적의 대상 지정 제한(범위 스킬은 그대로), 안개 끔 회귀, 적 AI가 아는 정보만 쓰는지와 탐색 이동.
/// </summary>
[Category("SrpM1All")]
public class SrpM1Phase12Tests
{
    // ── 가시 칸 ──────────────────────────────────────────────────────────────

    [TestCase(TestName = "안개: 시야 거리 안의 칸만 보이고 칸 목록과 칸 판정이 같다")]
    public void Fog_VisibleTilesFollowSightRange()
    {
        var state = CreateState(9, 5, sight: 3);
        AddUnit(state, id: 1, owner: 0, x: 0, y: 2);

        Assert.That(SrpVisibility.IsTileVisibleTo(state, 0, 3, 2), Is.True);
        Assert.That(SrpVisibility.IsTileVisibleTo(state, 0, 3, 4), Is.True, "체비셰프 거리 3");
        Assert.That(SrpVisibility.IsTileVisibleTo(state, 0, 4, 2), Is.False);
        Assert.That(SrpVisibility.IsTileVisibleTo(state, 1, 0, 3), Is.False, "유닛이 없는 진영은 아무것도 보지 못한다");

        var tiles = SrpVisibility.ComputeVisibleTiles(state, 0);
        for (int y = 0; y < state.Height; y++)
        for (int x = 0; x < state.Width; x++)
            Assert.That(tiles[state.Index(x, y)], Is.EqualTo(SrpVisibility.IsTileVisibleTo(state, 0, x, y)), $"({x},{y})");
    }

    [TestCase(TestName = "안개: 시야를 막는 지형 뒤의 칸과 적은 보이지 않는다")]
    public void Fog_TerrainBlocksSight()
    {
        var state = CreateState(9, 5, sight: 7, blocked: new[] { new Vector2Int(2, 2) });
        AddUnit(state, id: 1, owner: 0, x: 0, y: 2);
        var behindWall = AddUnit(state, id: 2, owner: 1, x: 4, y: 2);
        var inOpen = AddUnit(state, id: 3, owner: 1, x: 3, y: 0);

        Assert.That(SrpVisibility.IsUnitVisibleTo(state, 0, behindWall), Is.False);
        Assert.That(SrpVisibility.IsUnitVisibleTo(state, 0, inOpen), Is.True);
        Assert.That(SrpVisibility.GetVisibleEnemies(state, 0), Is.EquivalentTo(new[] { inOpen }));
    }

    [TestCase(TestName = "안개: 유닛은 시야를 막지 않는다")]
    public void Fog_UnitsDoNotBlockSight()
    {
        var state = CreateState(9, 5, sight: 7);
        AddUnit(state, id: 1, owner: 0, x: 0, y: 2);
        AddUnit(state, id: 2, owner: 1, x: 2, y: 2);
        var behind = AddUnit(state, id: 3, owner: 1, x: 4, y: 2);

        Assert.That(SrpVisibility.IsUnitVisibleTo(state, 0, behind), Is.True);
    }

    [TestCase(TestName = "안개: 같은 진영 유닛끼리 시야를 공유한다")]
    public void Fog_AlliesShareSight()
    {
        var state = CreateState(12, 5, sight: 3);
        AddUnit(state, id: 1, owner: 0, x: 0, y: 2);
        var enemy = AddUnit(state, id: 2, owner: 1, x: 8, y: 2);
        Assert.That(SrpVisibility.IsUnitVisibleTo(state, 0, enemy), Is.False);

        AddUnit(state, id: 3, owner: 0, x: 6, y: 2);
        Assert.That(SrpVisibility.IsUnitVisibleTo(state, 0, enemy), Is.True, "아군(6,2)이 보는 적은 진영 전체가 본다");
        Assert.That(SrpVisibility.IsUnitVisibleTo(state, 1, state.FindUnitById(1)), Is.False, "적은 (0,2)를 보지 못한다");
    }

    [TestCase(TestName = "안개: 승리 조건의 칸(거점, 도달 칸)은 항상 보인다")]
    public void Fog_VictoryTilesAlwaysVisible()
    {
        var state = CreateState(12, 5, sight: 2, victory: new[]
        {
            new SrpVictoryConditionData { type = SrpVictoryConditionTypes.HoldPoint, owner = 0, x = 9, y = 2, radius = 1, value = 2 },
        });
        AddUnit(state, id: 1, owner: 0, x: 0, y: 2);
        var holder = AddUnit(state, id: 2, owner: 1, x: 10, y: 3);

        Assert.That(SrpVisibility.IsTileVisibleTo(state, 0, 9, 2), Is.True);
        Assert.That(SrpVisibility.IsTileVisibleTo(state, 0, 10, 3), Is.True, "거점 반경 안");
        Assert.That(SrpVisibility.IsTileVisibleTo(state, 0, 7, 2), Is.False);
        Assert.That(SrpVisibility.IsUnitVisibleTo(state, 0, holder), Is.True, "거점 안의 적은 보인다");
    }

    // ── 기억 ─────────────────────────────────────────────────────────────────

    [TestCase(TestName = "안개: 마지막으로 본 위치를 기억하고, 그 칸이 비어 보이면 잊는다")]
    public void Fog_MemoryUpdatesAndForgets()
    {
        var state = CreateState(12, 5, sight: 3);
        AddUnit(state, id: 1, owner: 0, x: 0, y: 2);
        var enemy = AddUnit(state, id: 2, owner: 1, x: 3, y: 2);
        SrpVisibility.RefreshMemory(state);
        Assert.That(state.FogMemory.TryGetLastSeen(0, enemy.id, out var seen), Is.True);
        Assert.That(new Vector2Int(seen.x, seen.y), Is.EqualTo(new Vector2Int(3, 2)));

        // 적이 시야 밖으로 나가도 마지막으로 본 칸(3,2)을 기억한다. 그 칸은 아직 보이므로 바로 잊는다.
        enemy.anchorX = 9;
        SrpVisibility.RefreshMemory(state);
        Assert.That(state.FogMemory.TryGetLastSeen(0, enemy.id, out _), Is.False, "기억한 칸이 보이는데 적이 없으면 잊는다");

        // 다시 (3,2)에서 본 뒤, 그 칸이 보이지 않게 되면(보던 유닛이 쓰러짐) 마지막으로 본 칸이 남는다.
        enemy.anchorX = 3;
        SrpVisibility.RefreshMemory(state);
        state.FindUnitById(1).eliminated = true;
        enemy.anchorX = 10;
        SrpVisibility.RefreshMemory(state);
        Assert.That(state.FogMemory.TryGetLastSeen(0, enemy.id, out seen), Is.True);
        Assert.That(new Vector2Int(seen.x, seen.y), Is.EqualTo(new Vector2Int(3, 2)));
    }

    [TestCase(TestName = "안개: 기억은 Clone(되감기 스냅숏)에 들어가고 복제본과 따로 바뀐다")]
    public void Fog_MemoryIsPartOfSnapshot()
    {
        var state = CreateState(12, 5, sight: 3);
        var watcher = AddUnit(state, id: 1, owner: 0, x: 0, y: 2, moveRange: 4);
        var enemy = AddUnit(state, id: 2, owner: 1, x: 3, y: 2);
        SrpVisibility.RefreshMemory(state);

        var snapshot = state.Clone();
        Assert.That(snapshot.FogRule.enabled, Is.True);
        Assert.That(snapshot.FogRule, Is.Not.SameAs(state.FogRule));
        Assert.That(snapshot.FogMemory, Is.Not.SameAs(state.FogMemory));
        Assert.That(snapshot.FogMemory.TryGetLastSeen(0, enemy.id, out _), Is.True);

        // 원본에서 기억을 지워도 스냅숏은 그대로다(되감으면 그때의 기억으로 돌아간다).
        state.FogMemory.ForgetLastSeen(0, enemy.id);
        Assert.That(snapshot.FogMemory.TryGetLastSeen(0, enemy.id, out _), Is.True);

        // 이동은 기억을 갱신한다(SrpBattleFlow.Move).
        enemy.anchorX = 9;
        int remaining = SrpBattleFlow.BeginActivation(state, watcher, null);
        var costs = SrpBattleFlow.GetMoveCosts(state, watcher, remaining);
        Assert.That(costs.TryGetValue(new Vector2Int(4, 2), out int cost), Is.True);
        SrpBattleFlow.Move(state, watcher, 4, 2, cost, null);
        Assert.That(state.FogMemory.TryGetLastSeen(0, enemy.id, out var seen), Is.False, "(9,2)는 (4,2)에서 시야 3 밖");
        watcher.anchorX = 6;
        SrpVisibility.RefreshMemory(state);
        Assert.That(state.FogMemory.TryGetLastSeen(0, enemy.id, out seen), Is.True);
        Assert.That(seen.x, Is.EqualTo(9));
    }

    // ── 대상 지정 ────────────────────────────────────────────────────────────

    [TestCase(TestName = "안개: 보이지 않는 적은 기본 공격과 단일 대상 스킬로 고를 수 없다")]
    public void Fog_HiddenEnemyCannotBeTargeted()
    {
        var state = CreateState(9, 5, sight: 2);
        var shooter = AddUnit(state, id: 1, owner: 0, x: 0, y: 2, attackPower: 6, attackRange: 4,
            weaponClass: SrpWeaponClass.Firearm, maxAmmo: 1, ammo: 1);
        var hidden = AddUnit(state, id: 2, owner: 1, x: 4, y: 2);

        Assert.That(SrpVisibility.IsUnitVisibleTo(state, 0, hidden), Is.False);
        Assert.That(SrpCombatResolver.CanAttack(state, shooter, hidden), Is.False);
        int remaining = 0;
        var step = SrpBattleFlow.ExecuteAiAction(state, shooter, SrpEnemyAiAction.Attack(hidden.id), ref remaining, null);
        Assert.That(step.executed, Is.False);

        var single = new SrpSkillData
        {
            id = "test_single",
            skillType = SrpSkillType.Active,
            trigger = SrpSkillTrigger.OnActivate,
            targetType = SrpTargetType.SingleEnemy,
            range = 5,
            sightRule = SrpSightRule.None,
            effects = new[] { new SrpSkillEffect { type = SrpEffectType.Damage, value = 4 } },
        };
        Assert.That(SrpSkills.CanTargetTile(single, shooter, 4, 2, state), Is.False);

        // 같은 거리라도 보이면 고를 수 있다(안개를 끄면 지금까지와 같다).
        state.FogRule.enabled = false;
        Assert.That(SrpCombatResolver.CanAttack(state, shooter, hidden), Is.True);
        Assert.That(SrpSkills.CanTargetTile(single, shooter, 4, 2, state), Is.True);
    }

    [TestCase(TestName = "안개: 범위 스킬은 보이지 않는 칸에도 쓸 수 있고 그 칸의 유닛에게 그대로 적용된다")]
    public void Fog_AreaSkillHitsHiddenUnits()
    {
        var state = CreateState(9, 5, sight: 2);
        var caster = AddUnit(state, id: 1, owner: 0, x: 0, y: 2);
        var hidden = AddUnit(state, id: 2, owner: 1, x: 4, y: 2);
        var area = new SrpSkillData
        {
            id = "test_area",
            skillType = SrpSkillType.Active,
            trigger = SrpSkillTrigger.OnActivate,
            targetType = SrpTargetType.AreaEnemy,
            range = 5,
            areaSize = 1,
            effects = new[] { new SrpSkillEffect { type = SrpEffectType.Damage, value = 6 } },
        };

        Assert.That(SrpSkills.CanTargetTile(area, caster, 4, 2, state), Is.True);
        Assert.That(SrpSkills.GetSkillAffectedUnits(area, caster, 4, 2, state), Has.Member(hidden));
    }

    // ── 안개 끔 회귀 ─────────────────────────────────────────────────────────

    [TestCase(TestName = "안개 끔: 기본 설정은 끔이고 모든 칸과 유닛이 보이며 기억을 쌓지 않는다")]
    public void FogOff_DefaultIsOffAndEverythingVisible()
    {
        var state = CreateState(12, 5, sight: 2);
        state.FogRule = SrpFogRule.CreateDefault();
        Assert.That(state.FogRule.enabled, Is.False);
        Assert.That(new SrpBattleState().FogRule.enabled, Is.False);
        AddUnit(state, id: 1, owner: 0, x: 0, y: 2);
        var far = AddUnit(state, id: 2, owner: 1, x: 11, y: 2);

        Assert.That(SrpVisibility.IsUnitVisibleTo(state, 0, far), Is.True);
        Assert.That(SrpVisibility.ComputeVisibleTiles(state, 0), Has.All.True);
        SrpVisibility.RefreshMemory(state);
        Assert.That(state.FogMemory.GetLastSeen(0), Is.Empty);
    }

    [TestCase(TestName = "안개 끔: AI 시뮬레이션 결과가 안개 설정이 없을 때와 같다")]
    public void FogOff_SimulationMatchesNoFogConfig()
    {
        var baseline = RunSim(null, SrpMapPreset.M1QaIntegrated, 6, 20260418);
        var off = RunSim(SrpFogRule.CreateDefault(), SrpMapPreset.M1QaIntegrated, 6, 20260418);
        AssertSameReport(baseline, off);
    }

    [TestCase(TestName = "안개 설정: 로비 기본은 끔이고 핫시트에서는 FogInHotseat를 켜야 적용된다")]
    public void FogSettings_HotseatNeedsOptIn()
    {
        bool fog = SrpGameSettings.FogEnabled;
        bool ai = SrpGameSettings.EnemyAiEnabled;
        bool hotseat = SrpGameSettings.FogInHotseat;
        int sight = SrpGameSettings.FogSightRange;
        try
        {
            Assert.That(SrpGameSettings.FogEnabled, Is.False, "기본값");
            Assert.That(SrpGameSettings.FogInHotseat, Is.False, "기본값");
            Assert.That(SrpGameSettings.BuildFogRule().enabled, Is.False);

            SrpGameSettings.FogEnabled = true;
            SrpGameSettings.EnemyAiEnabled = true;
            SrpGameSettings.FogSightRange = 5;
            var rule = SrpGameSettings.BuildFogRule();
            Assert.That(rule.enabled, Is.True);
            Assert.That(rule.SightRange, Is.EqualTo(5));

            SrpGameSettings.EnemyAiEnabled = false;
            Assert.That(SrpGameSettings.BuildFogRule().enabled, Is.False, "핫시트 기본은 안개 없음");
            SrpGameSettings.FogInHotseat = true;
            Assert.That(SrpGameSettings.BuildFogRule().enabled, Is.True);
        }
        finally
        {
            SrpGameSettings.FogEnabled = fog;
            SrpGameSettings.EnemyAiEnabled = ai;
            SrpGameSettings.FogInHotseat = hotseat;
            SrpGameSettings.FogSightRange = sight;
        }
    }

    // ── 적 AI ────────────────────────────────────────────────────────────────

    [TestCase(TestName = "안개: 적 AI는 보이지 않는 적을 판단에서 빼고 아는 적만 쓴다")]
    public void FogAi_UsesOnlyKnownEnemies()
    {
        // 사격수(0,2, 사거리 4)에게 보이는 적(2,2)과, 사거리 안이지만 시야 3 밖의 약한 적(4,0)이 있다.
        var state = CreateState(9, 5, sight: 3);
        var shooter = AddUnit(state, id: 1, owner: 1, x: 0, y: 2, attackPower: 8, attackRange: 4, moveRange: 3,
            weaponClass: SrpWeaponClass.Firearm, maxAmmo: 1, ammo: 1);
        var visible = AddUnit(state, id: 2, owner: 0, x: 2, y: 2);
        var hiddenWeak = AddUnit(state, id: 3, owner: 0, x: 4, y: 0);
        hiddenWeak.hp = 1;
        hiddenWeak.pg = 1;
        hiddenWeak.groggy = true;
        Assert.That(SrpVisibility.IsUnitVisibleTo(state, 1, hiddenWeak), Is.False);

        var withFog = SrpEnemyAi.Decide(state, shooter, 3, false);
        Assert.That(withFog.targetUnitId, Is.Not.EqualTo(hiddenWeak.id), "보이지 않는 적을 노렸습니다");

        // 같은 판단: 안개를 끄고 보이지 않는 적을 아예 뺀 전장.
        var known = state.Clone();
        known.FogRule.enabled = false;
        known.Units.Remove(known.FindUnitById(hiddenWeak.id));
        var expected = SrpEnemyAi.Decide(known, known.FindUnitById(shooter.id), 3, false);
        Assert.That(withFog.type, Is.EqualTo(expected.type));
        Assert.That(withFog.targetUnitId, Is.EqualTo(expected.targetUnitId));
        Assert.That(new Vector2Int(withFog.x, withFog.y), Is.EqualTo(new Vector2Int(expected.x, expected.y)));

        // 안개를 끄면 보이지 않던 적도 지금 자리에서 쏠 수 있는 대상이다(위 비교가 의미 있는지 확인).
        state.FogRule.enabled = false;
        Assert.That(SrpCombatResolver.CanAttack(state, shooter, hiddenWeak), Is.True);
    }

    [TestCase(TestName = "안개: 적 AI의 위험 판단은 보이지 않는 적을 세지 않는다")]
    public void FogAi_DangerCountsOnlyKnownEnemies()
    {
        // 11차 사격수 후퇴 전장: 사격수(3,2)는 적 사격수 둘(9,2)(9,3)이 한 차례에 HP 40을 쏠 수 있는 칸에 있다(HP 30).
        // 보이는 적(5,0)은 지금 자리에서 쏠 수 있다. 시야 4면 그 적만 보이고 사격수 둘은 보이지 않는다.
        var state = CreateState(12, 5, sight: 4);
        var shooter = AddUnit(state, id: 1, owner: 1, x: 3, y: 2, attackPower: 8, attackRange: 4, moveRange: 3,
            weaponClass: SrpWeaponClass.Firearm, maxAmmo: 1, ammo: 1);
        AddUnit(state, id: 2, owner: 1, x: 0, y: 0);
        var target = AddUnit(state, id: 3, owner: 0, x: 5, y: 0);
        var hiddenA = AddUnit(state, id: 4, owner: 0, x: 9, y: 2, attackPower: 8, attackRange: 4, moveRange: 2,
            weaponClass: SrpWeaponClass.Firearm, maxAmmo: 1, ammo: 1);
        var hiddenB = AddUnit(state, id: 5, owner: 0, x: 9, y: 3, attackPower: 8, attackRange: 4, moveRange: 2,
            weaponClass: SrpWeaponClass.Firearm, maxAmmo: 1, ammo: 1);
        Assert.That(SrpVisibility.IsUnitVisibleTo(state, 1, target), Is.True);
        Assert.That(SrpVisibility.IsUnitVisibleTo(state, 1, hiddenA), Is.False);
        Assert.That(SrpVisibility.IsUnitVisibleTo(state, 1, hiddenB), Is.False);

        // 안개 켬: 지금 칸이 위험한 줄 모르므로 물러나지 않고 보이는 적을 쏜다.
        var blind = SrpEnemyAi.Decide(state, shooter, 3, false);
        Assert.That(blind.type, Is.EqualTo(SrpEnemyAiActionType.Attack), "보이지 않는 사격수의 위험을 셌습니다");
        Assert.That(blind.targetUnitId, Is.EqualTo(target.id));

        // 안개 끔: 11차와 같이 덜 위험한 칸(x <= 2)으로 먼저 물러난다.
        state.FogRule.enabled = false;
        var careful = SrpEnemyAi.Decide(state, shooter, 3, false);
        Assert.That(careful.type, Is.EqualTo(SrpEnemyAiActionType.Move));
        Assert.That(careful.x, Is.LessThanOrEqualTo(2));
    }

    [TestCase(TestName = "안개: 적 AI는 보이지 않는 적의 실제 위치가 아니라 마지막으로 본 위치로 다가간다")]
    public void FogAi_ApproachesLastSeenPosition()
    {
        var state = CreateState(14, 7, sight: 3);
        var actor = AddUnit(state, id: 1, owner: 1, x: 6, y: 3, attackPower: 6, moveRange: 3);
        var enemy = AddUnit(state, id: 2, owner: 0, x: 9, y: 3);
        SrpVisibility.RefreshMemory(state);
        Assert.That(state.FogMemory.TryGetLastSeen(1, enemy.id, out _), Is.True);

        // 적이 보이지 않는 쪽(위)으로 옮겼다. 기억한 칸(9,3)은 actor에게 보이므로 먼저 actor를 비켜 둔다.
        actor.anchorX = 2;
        enemy.anchorX = 13;
        enemy.anchorY = 0;
        SrpVisibility.RefreshMemory(state);
        Assert.That(state.FogMemory.TryGetLastSeen(1, enemy.id, out var seen), Is.True);
        Assert.That(new Vector2Int(seen.x, seen.y), Is.EqualTo(new Vector2Int(9, 3)));

        var action = SrpEnemyAi.Decide(state, actor, 3, false);
        Assert.That(action.type, Is.EqualTo(SrpEnemyAiActionType.Move));
        Assert.That(Chebyshev(action.x, action.y, 9, 3), Is.LessThan(Chebyshev(2, 3, 9, 3)), "기억한 칸으로 다가가야 합니다");
        Assert.That(action.y, Is.EqualTo(3), "실제 위치(13,0) 쪽으로 틀지 않습니다");
    }

    [TestCase(TestName = "안개: 아는 적이 없으면 적 AI는 상대 시작 위치 쪽으로 탐색한다")]
    public void FogAi_ExploresTowardEnemyStart()
    {
        var state = CreateState(14, 5, sight: 3);
        var actor = AddUnit(state, id: 1, owner: 1, x: 12, y: 2, attackPower: 6, moveRange: 3);
        var enemy = AddUnit(state, id: 2, owner: 0, x: 1, y: 2);
        SrpVisibility.RecordStartCenters(state);
        Assert.That(SrpVisibility.HasKnownEnemies(state, 1), Is.False);

        var action = SrpEnemyAi.Decide(state, actor, 3, false);
        Assert.That(action.type, Is.EqualTo(SrpEnemyAiActionType.Move));
        Assert.That(action.x, Is.EqualTo(9), "짧은 이동 거리(3)만큼 상대 시작 위치(1,2) 쪽으로");

        // 안개를 끄면 적이 보이므로 탐색이 아니라 적에게 다가간다(같은 쪽이지만 판단 경로가 다르다). 안개 끔은 탐색하지 않는다.
        var noEnemies = state.Clone();
        noEnemies.FogRule.enabled = false;
        noEnemies.Units.Remove(noEnemies.FindUnitById(enemy.id));
        var idle = SrpEnemyAi.Decide(noEnemies, noEnemies.FindUnitById(actor.id), 3, false);
        Assert.That(idle.type, Is.Not.EqualTo(SrpEnemyAiActionType.Move), "안개가 꺼져 있으면 적이 없을 때 탐색하지 않는다");
    }

    [TestCase(TestName = "안개: 상대 시작 위치에 닿으면 가장 가까운 보이지 않는 칸으로 탐색한다")]
    public void FogAi_ExploresNearestUnseenTileAfterArriving()
    {
        var state = CreateState(14, 5, sight: 2);
        var actor = AddUnit(state, id: 1, owner: 1, x: 2, y: 2, attackPower: 6, moveRange: 3);
        AddUnit(state, id: 2, owner: 0, x: 1, y: 2);
        SrpVisibility.RecordStartCenters(state);
        state.FindUnitById(2).anchorX = 13;
        state.FindUnitById(2).anchorY = 4;

        // 시야 2라 x >= 5는 보이지 않는다. 짧은 이동(3)으로 닿는 가장 가까운 보이지 않는 칸으로 간다.
        var action = SrpEnemyAi.Decide(state, actor, 3, false);
        Assert.That(action.type, Is.EqualTo(SrpEnemyAiActionType.Move));
        Assert.That(SrpVisibility.IsTileVisibleTo(state, 1, action.x, action.y), Is.False);
        Assert.That(action.x, Is.EqualTo(5));
    }

    [TestCase(TestName = "안개: 탐색은 여러 활성화에 걸쳐 이미 본 곳(상대 시작 위치)으로 되돌아가지 않는다")]
    public void FogAi_ExplorationDoesNotOscillate()
    {
        // PR #113 리뷰: 도착 판정을 지금 거리로만 하면, 보이지 않는 칸으로 나간 뒤 다음 활성화에 시작 위치로 되돌아왔다.
        var state = CreateState(14, 5, sight: 2);
        var actor = AddUnit(state, id: 1, owner: 1, x: 2, y: 2, attackPower: 6, moveRange: 3);
        var enemy = AddUnit(state, id: 2, owner: 0, x: 1, y: 2);
        SrpVisibility.RecordStartCenters(state);
        enemy.anchorX = 13;
        enemy.anchorY = 4;

        int previousX = actor.anchorX;
        for (int activation = 0; activation < 3; activation++)
        {
            actor.actionPoints = actor.maxActionPoints;
            int remaining = SrpBattleFlow.BeginActivation(state, actor, null);
            var action = SrpEnemyAi.Decide(state, actor, remaining, false);
            Assert.That(action.type, Is.EqualTo(SrpEnemyAiActionType.Move), $"활성화 {activation + 1}");
            var step = SrpBattleFlow.ExecuteAiAction(state, actor, action, ref remaining, null);
            Assert.That(step.executed, Is.True);
            Assert.That(actor.anchorX, Is.GreaterThan(previousX), $"활성화 {activation + 1}에서 되돌아갔습니다({actor.anchorX},{actor.anchorY})");
            previousX = actor.anchorX;
        }
    }

    [TestCase(TestName = "안개 켬: AI 시뮬레이션이 끝까지 돌고 같은 시드면 같은 결과다")]
    public void FogOn_SimulationRunsDeterministically()
    {
        var first = RunSim(SrpFogRule.CreateEnabled(), SrpMapPreset.M1OpeningPrototype, 4, 20260608);
        var second = RunSim(SrpFogRule.CreateEnabled(), SrpMapPreset.M1OpeningPrototype, 4, 20260608);
        AssertSameReport(first, second);
        Assert.That(first.outcome.averageRounds, Is.GreaterThan(0f));
    }

    // ── 도움 함수 ────────────────────────────────────────────────────────────

    static SrpSimReport RunSim(SrpFogRule fog, SrpMapPreset preset, int trials, int seed)
    {
        var config = new SrpBattleSimConfig
        {
            mapPreset = preset,
            trials = trials,
            maxRounds = 24,
            baseSeed = seed,
            sampleSeedCount = 1,
            owner0Policy = new SrpHeuristicAiPolicy(),
            owner1Policy = new SrpHeuristicAiPolicy(),
            thresholds = SrpSimThresholdConfig.Default(),
            fogRule = fog,
        };
        return SrpBattleSimRunner.RunBatch(config, writeReport: false).report;
    }

    static void AssertSameReport(SrpSimReport a, SrpSimReport b)
    {
        Assert.That(b.outcome.averageRounds, Is.EqualTo(a.outcome.averageRounds));
        Assert.That(b.outcome.owner0WinRate, Is.EqualTo(a.outcome.owner0WinRate));
        Assert.That(b.outcome.owner1WinRate, Is.EqualTo(a.outcome.owner1WinRate));
        Assert.That(b.outcome.drawRate, Is.EqualTo(a.outcome.drawRate));
        Assert.That(b.combat.firearmHpShare, Is.EqualTo(a.combat.firearmHpShare));
        Assert.That(b.actions.skillUsesPerBattle, Is.EqualTo(a.actions.skillUsesPerBattle));
        Assert.That(b.actions.reloadsPerBattle, Is.EqualTo(a.actions.reloadsPerBattle));
        Assert.That(b.actions.overwatchArmsPerBattle, Is.EqualTo(a.actions.overwatchArmsPerBattle));
    }

    static int Chebyshev(int ax, int ay, int bx, int by)
    {
        return Mathf.Max(Mathf.Abs(ax - bx), Mathf.Abs(ay - by));
    }

    /// <summary>안개를 켠 빈 맵. blocked는 이동 불가(시야 차단) 칸.</summary>
    static SrpBattleState CreateState(
        int width,
        int height,
        int sight,
        Vector2Int[] blocked = null,
        SrpVictoryConditionData[] victory = null)
    {
        var walk = new bool[width * height];
        for (int i = 0; i < walk.Length; i++)
            walk[i] = true;
        if (blocked != null)
            foreach (var tile in blocked)
                walk[tile.y * width + tile.x] = false;
        var state = SrpBattleState.FromMap(new SrpMapFileV1
        {
            width = width,
            height = height,
            walkable = walk,
            playerOrder = new[] { 0, 1 },
            victory = new SrpVictoryRuleData
            {
                conditions = victory ?? new SrpVictoryConditionData[0],
                defeatConditions = new SrpVictoryConditionData[0],
            },
        });
        state.FogRule = SrpFogRule.CreateEnabled(sight);
        return state;
    }

    /// <summary>AI 테스트용 유닛(11차 테스트와 같은 기본값). 총이 없는 근접 유닛이 기본이고 반응(RP)은 0이다.</summary>
    static SrpUnitRuntime AddUnit(
        SrpBattleState state,
        int id,
        int owner,
        int x,
        int y,
        int attackPower = 0,
        int attackRange = 1,
        int moveRange = 0,
        SrpWeaponClass weaponClass = SrpWeaponClass.Melee,
        int maxAmmo = 0,
        int ammo = 0)
    {
        var unit = new SrpUnitRuntime
        {
            id = id,
            owner = owner,
            displayName = $"U{id}",
            anchorX = x,
            anchorY = y,
            hp = 30,
            maxHp = 30,
            pg = 20,
            maxPg = 20,
            attackPower = attackPower,
            attackRange = attackRange,
            moveRange = moveRange,
            weaponClass = weaponClass,
            maxAmmo = maxAmmo,
            ammo = ammo,
            actionPoints = 2,
            maxActionPoints = 2,
            reactionPoints = 0,
            maxReactionPoints = 1,
            speed = 10,
            stance = SrpStance.Defensive,
        };
        state.Units.Add(unit);
        state.RebuildEngagements();
        return unit;
    }
}
