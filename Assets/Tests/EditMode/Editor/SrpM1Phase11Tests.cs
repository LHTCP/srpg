using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// 11차 테스트: 8차에서 남긴 적 AI 마무리.
/// 지휘관 후퇴(이미 위험한 칸이면 덜 위험한 칸으로), 맵에 추가한 승리 조건의 AI 힌트(ISrpVictoryAiHintSource),
/// AI끼리 붙을 때 먼저 움직이는 쪽이 지던 문제(쉽게 쓰러지는 유닛의 위험 회피, 지형 사선을 보는 위험 판단).
/// </summary>
[Category("SrpM1All")]
public class SrpM1Phase11Tests
{
    // ── 지휘관 후퇴 ──────────────────────────────────────────────────────────

    [TestCase(TestName = "적 AI 지휘관은 이미 위험한 칸에 있으면 위험하지 않은 칸으로 물러난다")]
    public void EnemyAi_CommanderRetreatsFromLethalTile()
    {
        // 지휘관(3,2)은 사격수 둘(9,2)(9,3)이 한 번 움직여 쏘면 HP 40을 맞는다(HP 30). x <= 2면 닿지 않는다.
        var state = CreateRetreatState(out var commander, out _, out _);

        var retreat = SrpEnemyAi.Decide(state, commander, 3, false);
        Assert.That(retreat.type, Is.EqualTo(SrpEnemyAiActionType.Move), "위험한 칸에 그대로 있었습니다.");
        Assert.That((retreat.x, retreat.y), Is.EqualTo((2, 2)), "가장 가까운 안전한 칸으로 물러나야 합니다.");

        // 공격을 마친 뒤(AP 1)에도 이동하지 않았으면 물러난다.
        var afterAttack = CreateRetreatState(out var attacked, out _, out _);
        attacked.actionPoints = 1;
        var late = SrpEnemyAi.Decide(afterAttack, attacked, 3, true);
        Assert.That(late.type, Is.EqualTo(SrpEnemyAiActionType.Move));
        Assert.That(late.x, Is.LessThanOrEqualTo(2));
    }

    [TestCase(TestName = "적 AI 지휘관은 제자리 공격으로 적을 쓰러뜨릴 수 있으면 물러나기보다 공격하고, 아니면 먼저 물러난다")]
    public void EnemyAi_CommanderFinishesKillBeforeRetreating()
    {
        // 권총(공격력 6, HP 10) 사거리 안에 HP 5인 적이 있으면 처치가 먼저다.
        var state = CreateRetreatState(out var commander, out _, out _);
        var weak = AddUnit(state, id: 10, owner: 0, x: 5, y: 2);
        weak.hp = 5;
        var kill = SrpEnemyAi.Decide(state, commander, 3, false);
        Assert.That(kill.type, Is.EqualTo(SrpEnemyAiActionType.Attack));
        Assert.That(kill.targetUnitId, Is.EqualTo(weak.id));

        // 쓰러뜨리지 못하는 공격이면 위험한 칸에서 먼저 물러난다.
        weak.hp = 30;
        var retreat = SrpEnemyAi.Decide(state, commander, 3, false);
        Assert.That(retreat.type, Is.EqualTo(SrpEnemyAiActionType.Move));
        Assert.That(retreat.x, Is.LessThan(3));
    }

    [TestCase(TestName = "적 AI 지휘관의 후퇴는 혼자 남았거나 지휘관 처치 규칙이 꺼진 맵에서는 하지 않는다")]
    public void EnemyAi_CommanderRetreatOnlyWhileHolding()
    {
        var alone = CreateRetreatState(out var commander, out var ally, out _);
        alone.RemoveUnit(ally);
        var advance = SrpEnemyAi.Decide(alone, commander, 3, false);
        Assert.That(advance.type == SrpEnemyAiActionType.Move && advance.x <= 2, Is.False, "혼자 남은 지휘관이 물러났습니다.");

        var ruleOff = CreateRetreatState(out var leader, out _, out _, commanderRule: false);
        var plain = SrpEnemyAi.Decide(ruleOff, leader, 3, false);
        Assert.That(plain.type == SrpEnemyAiActionType.Move && plain.x <= 2, Is.False, "규칙이 꺼진 맵에서 물러났습니다.");
    }

    [TestCase(TestName = "적 AI 지휘관은 물러날 칸을 고를 때 자기가 비운 칸을 지나 따라오는 적도 센다")]
    public void EnemyAi_CommanderRetreatCountsPathThroughVacatedTile()
    {
        // 폭 1칸 통로(8x1). 근접 적(1,0, 이동 3, 근접 HP 5)이 지휘관(3,0, HP 5)을 노린다. 아군은 통로 끝(7,0).
        // 지휘관이 비우면 적은 (3,0)을 지나 (4,0)까지 와서 (4,0)(5,0)을 칠 수 있다. 안전한 칸은 (6,0)뿐이다.
        // (PR #112 리뷰: 지휘관 칸을 막힌 칸으로 두고 길을 찾으면 (4,0)이 안전해 보였다)
        var state = CreateRuleState(width: 8, height: 1);
        state.VictoryRule.commanderKill = true;
        var commander = AddUnit(state, id: 1, owner: 1, x: 3, y: 0, moveRange: 3);
        commander.isCommander = true;
        commander.hp = 5;
        AddUnit(state, id: 2, owner: 1, x: 7, y: 0);
        AddUnit(state, id: 3, owner: 0, x: 1, y: 0, attackPower: 20, moveRange: 3);

        var retreat = SrpEnemyAi.Decide(state, commander, 3, false);
        Assert.That(retreat.type, Is.EqualTo(SrpEnemyAiActionType.Move));
        Assert.That((retreat.x, retreat.y), Is.EqualTo((6, 0)));
    }

    // ── 쉽게 쓰러지는 유닛의 위험 회피 ───────────────────────────────────────

    [TestCase(TestName = "사격 역할은 앞에 설 아군이 있으면 위험한 칸으로 다가가지 않고, 없으면 평소처럼 다가간다")]
    public void EnemyAi_ShooterAvoidsLethalTileWhileFrontLineRemains()
    {
        // 사격수(1,2)는 x >= 3에 서면 적 사격수 둘에게 HP 40을 맞을 수 있다(HP 30). 지금 칸은 안전하다.
        var state = CreateFragileState(out var shooter, out var frontLine);
        var careful = SrpEnemyAi.Decide(state, shooter, 3, false);
        Assert.That(careful.type == SrpEnemyAiActionType.Move && careful.x >= 3, Is.False,
            $"앞에 설 아군이 있는데 위험한 칸({careful.x},{careful.y})으로 다가갔습니다.");

        // 앞에 설 아군이 없으면(모두 피하기만 하면 고착된다) 평소처럼 다가간다.
        state.RemoveUnit(frontLine);
        var plain = SrpEnemyAi.Decide(state, shooter, 3, false);
        Assert.That(plain.type, Is.EqualTo(SrpEnemyAiActionType.Move));
        Assert.That(plain.x, Is.GreaterThanOrEqualTo(3));
    }

    [TestCase(TestName = "사격 역할은 이미 위험한 칸에 있으면 앞에 설 아군이 있을 때 물러난다")]
    public void EnemyAi_ShooterRetreatsFromLethalTile()
    {
        var state = CreateFragileState(out var shooter, out var frontLine);
        shooter.anchorX = 3;
        var retreat = SrpEnemyAi.Decide(state, shooter, 3, false);
        Assert.That(retreat.type, Is.EqualTo(SrpEnemyAiActionType.Move));
        Assert.That(retreat.x, Is.LessThanOrEqualTo(2));

        state.RemoveUnit(frontLine);
        var plain = SrpEnemyAi.Decide(state, shooter, 3, false);
        Assert.That(plain.type == SrpEnemyAiActionType.Move && plain.x <= 2, Is.False, "앞에 설 아군이 없는데 물러났습니다.");
    }

    [TestCase(TestName = "HP가 절반 이하인 유닛은 위험한 공격 칸으로 나서지 않고, HP가 넉넉하면 같은 칸으로 공격하러 간다")]
    public void EnemyAi_LowHpUnitAvoidsLethalAttackTile()
    {
        // 근접 유닛(1,2)이 적(6,2)을 치려면 사격수(9,2)의 사거리(HP 20) 안으로 들어가야 한다.
        var state = CreateLowHpState(out var unit, out var target);
        var attack = SrpEnemyAi.Decide(state, unit, 4, false);
        Assert.That(attack.type, Is.EqualTo(SrpEnemyAiActionType.Move));
        Assert.That(Chebyshev(attack.x, attack.y, target.anchorX, target.anchorY), Is.EqualTo(1), "HP가 넉넉한데 공격하러 가지 않았습니다.");

        unit.hp = 15;
        var careful = SrpEnemyAi.Decide(state, unit, 4, false);
        Assert.That(careful.type == SrpEnemyAiActionType.Move
            && Chebyshev(careful.x, careful.y, target.anchorX, target.anchorY) <= 1, Is.False,
            "HP가 절반 이하인데 위험한 공격 칸으로 나섰습니다.");
    }

    [TestCase(TestName = "위험 판단은 벽이 막은 사선과 갈 수 없는 길을 위협으로 세지 않는다")]
    public void EnemyAi_DangerIgnoresBlockedLines()
    {
        // 사격수(1,2) 앞 x = 5 세로 벽(y = 0~4)이 시야와 길을 모두 막는다. 적 사격수는 벽 너머에서 다가올 수 없다.
        var state = CreateFragileState(out var shooter, out _);
        for (int y = 0; y < state.Height; y++)
        {
            state.Walkable[state.Index(5, y)] = false;
            state.CoverObjects.Add(new SrpCoverObjectData { x = 5, y = y, coverDef = 2, coverGrd = 1, blocksLineOfSight = true });
        }
        shooter.anchorX = 3;
        // 벽이 없으면 위험한 칸(3,2)이지만, 벽이 있으면 안전하므로 물러나지 않는다.
        var stay = SrpEnemyAi.Decide(state, shooter, 3, false);
        Assert.That(stay.type == SrpEnemyAiActionType.Move && stay.x <= 2, Is.False, "막힌 사선을 위협으로 보고 물러났습니다.");
    }

    // ── 맵에 추가한 승리 조건의 AI 힌트 ─────────────────────────────────────

    [TestCase(TestName = "추가 조건이 목표 칸 힌트를 내면 적 AI가 그 칸으로 가고, 힌트가 없으면 판단에 쓰지 않는다")]
    public void EnemyAi_UsesReachHintFromCustomCondition()
    {
        var hinted = new ExtractCondition("p11_extract", true);
        var silent = new ExtractCondition("p11_extract_silent", false);
        SrpVictory.Register(hinted);
        SrpVictory.Register(silent);
        try
        {
            var state = CreateRuleState(victory: new[]
            {
                new SrpVictoryConditionData { type = hinted.Type, owner = 1, x = 5, y = 2 },
            });
            var runner = AddUnit(state, id: 1, owner: 1, x: 3, y: 2, attackPower: 8, moveRange: 4);
            AddUnit(state, id: 2, owner: 0, x: 3, y: 3);

            var move = SrpEnemyAi.Decide(state, runner, 4, false);
            Assert.That(move.type, Is.EqualTo(SrpEnemyAiActionType.Move));
            Assert.That((move.x, move.y), Is.EqualTo((5, 2)));
            int remaining = 4;
            SrpBattleFlow.ExecuteAiAction(state, runner, move, ref remaining, null);
            var result = SrpVictory.Evaluate(state);
            Assert.That(result.winnerOwner, Is.EqualTo(1));
            Assert.That(result.conditionType, Is.EqualTo(hinted.Type));

            // 힌트를 내지 않는 조건은 판정만 하고 AI는 모른다: 옆의 적을 공격한다.
            var plain = CreateRuleState(victory: new[]
            {
                new SrpVictoryConditionData { type = silent.Type, owner = 1, x = 5, y = 2 },
            });
            var other = AddUnit(plain, id: 1, owner: 1, x: 3, y: 2, attackPower: 8, moveRange: 4);
            AddUnit(plain, id: 2, owner: 0, x: 3, y: 3);
            Assert.That(SrpEnemyAi.Decide(plain, other, 4, false).type, Is.EqualTo(SrpEnemyAiActionType.Attack));
        }
        finally
        {
            SrpVictory.Unregister(hinted.Type);
            SrpVictory.Unregister(silent.Type);
        }
    }

    [TestCase(TestName = "추가 조건이 처치할 유닛 힌트를 내면 적 AI가 그 유닛을 먼저 노리고, 상대의 처치 대상인 자기 유닛은 나서지 않는다")]
    public void EnemyAi_UsesDefeatUnitsHintFromCustomCondition()
    {
        var vip = new VipCondition();
        SrpVictory.Register(vip);
        try
        {
            var state = CreateRuleState(victory: new[]
            {
                new SrpVictoryConditionData { type = vip.Type, owner = 1, targetId = "p11_vip" },
                new SrpVictoryConditionData { type = vip.Type, owner = 0, targetId = "p11_envoy" },
            });
            var attacker = AddUnit(state, id: 1, owner: 1, x: 2, y: 2, attackPower: 8);
            var wounded = AddUnit(state, id: 2, owner: 0, x: 3, y: 2);
            wounded.hp = 20;
            var target = AddUnit(state, id: 3, owner: 0, x: 2, y: 3);
            target.templateId = "p11_vip";
            Assert.That(SrpEnemyAi.Decide(state, attacker, 0, false).targetUnitId, Is.EqualTo(target.id),
                "처치할 유닛보다 다른 유닛을 먼저 노렸습니다.");

            // 상대가 처치하면 이기는 자기 유닛은 지휘관처럼 공격으로 이어지지 않는 접근 이동을 하지 않는다.
            var envoy = AddUnit(state, id: 4, owner: 1, x: 8, y: 0, attackPower: 6, moveRange: 2);
            envoy.templateId = "p11_envoy";
            Assert.That(SrpEnemyAi.Decide(state, envoy, 2, false).type, Is.EqualTo(SrpEnemyAiActionType.EndTurn));
            envoy.templateId = "p11_plain";
            Assert.That(SrpEnemyAi.Decide(state, envoy, 2, false).type, Is.EqualTo(SrpEnemyAiActionType.Move));

            // 판정: 처치할 유닛을 모두 잃은 진영의 상대가 이긴다.
            state.RemoveUnit(target);
            var result = SrpVictory.Evaluate(state);
            Assert.That(result.winnerOwner, Is.EqualTo(1));
            Assert.That(result.conditionType, Is.EqualTo(vip.Type));
        }
        finally
        {
            SrpVictory.Unregister(vip.Type);
        }
    }

    [TestCase(TestName = "추가 조건이 거점 힌트를 내면 적 AI가 우리 편이 없는 거점으로 들어간다")]
    public void EnemyAi_UsesZoneHintFromCustomCondition()
    {
        var zone = new ZoneCondition();
        SrpVictory.Register(zone);
        try
        {
            var state = CreateRuleState(victory: new[]
            {
                new SrpVictoryConditionData { type = zone.Type, owner = 1, x = 5, y = 0 },
            });
            var unit = AddUnit(state, id: 1, owner: 1, x: 2, y: 0, attackPower: 6, moveRange: 3);
            AddUnit(state, id: 2, owner: 0, x: 2, y: 4);

            var move = SrpEnemyAi.Decide(state, unit, 3, false);
            Assert.That(move.type, Is.EqualTo(SrpEnemyAiActionType.Move));
            Assert.That((move.x, move.y), Is.EqualTo((5, 0)));
        }
        finally
        {
            SrpVictory.Unregister(zone.Type);
        }
    }

    [TestCase(TestName = "내장 추가 조건도 같은 AI 힌트를 낸다")]
    public void BuiltInConditions_ExposeAiHints()
    {
        var hints = new List<SrpVictoryAiHint>();
        Assert.That(SrpVictory.CollectAiHints(null, new SrpVictoryConditionData
        {
            type = SrpVictoryConditionTypes.HoldPoint, owner = 1, x = 4, y = 3, radius = 1, value = 2,
        }, hints), Is.True);
        Assert.That(hints[0].kind, Is.EqualTo(SrpVictoryAiHintKind.HoldZone));
        Assert.That((hints[0].owner, hints[0].x, hints[0].y, hints[0].radius), Is.EqualTo((1, 4, 3, 1)));
        Assert.That(hints[0].IsInZone(5, 4), Is.True);
        Assert.That(hints[0].DistanceToZone(7, 3), Is.EqualTo(2));

        hints.Clear();
        SrpVictory.CollectAiHints(null, new SrpVictoryConditionData { type = SrpVictoryConditionTypes.ReachTile, owner = 0, x = 2, y = 1, targetId = "commander" }, hints);
        SrpVictory.CollectAiHints(null, new SrpVictoryConditionData { type = SrpVictoryConditionTypes.UnitLost, owner = 1, targetId = "vip" }, hints);
        SrpVictory.CollectAiHints(null, new SrpVictoryConditionData { type = SrpVictoryConditionTypes.SurviveRounds, owner = 0, value = 5 }, hints);
        Assert.That(hints.Count, Is.EqualTo(3));
        Assert.That((hints[0].kind, hints[0].x, hints[0].y, hints[0].targetId), Is.EqualTo((SrpVictoryAiHintKind.ReachTile, 2, 1, "commander")));
        Assert.That((hints[1].kind, hints[1].owner, hints[1].targetId), Is.EqualTo((SrpVictoryAiHintKind.LoseUnits, 1, "vip")));
        Assert.That((hints[2].kind, hints[2].owner), Is.EqualTo((SrpVictoryAiHintKind.SurviveRounds, 0)));

        // 대상이 빈 유닛 상실(전멸과 같아 판정에도 쓰지 않는다)과 등록되지 않은 조건은 힌트가 없다.
        hints.Clear();
        Assert.That(SrpVictory.CollectAiHints(null, new SrpVictoryConditionData { type = SrpVictoryConditionTypes.UnitLost, owner = 1 }, hints), Is.False);
        Assert.That(SrpVictory.CollectAiHints(null, new SrpVictoryConditionData { type = "p11_unknown" }, hints), Is.False);
        Assert.That(hints, Is.Empty);
    }

    // ── 시뮬레이션: 먼저 움직이는 쪽이 지던 문제 ──────────────────────────────

    [Category("SrpAiSim")]
    [TestCase(false, TestName = "QA 통합 맵 AI 대 AI: 먼저 움직이는 진영이 항상 지지는 않는다(짧은 이동/긴 이동 기본값)")]
    [TestCase(true, TestName = "QA 통합 맵 AI 대 AI: 먼저 움직이는 진영이 항상 지지는 않는다(기존 방식)")]
    public void QaIntegrated_HeuristicMirrorIsNotOneSided(bool legacy)
    {
        var config = new SrpBattleSimConfig
        {
            mapPreset = SrpMapPreset.M1QaIntegrated,
            trials = 300,
            maxRounds = 24,
            baseSeed = 20260418 + 200000,
            sampleSeedCount = 1,
            owner0Policy = new SrpHeuristicAiPolicy(),
            owner1Policy = new SrpHeuristicAiPolicy(),
            thresholds = SrpSimThresholdConfig.Default(),
            moveRule = legacy ? SrpMoveRule.CreateLegacy() : null,
        };

        var outcome = SrpBattleSimRunner.RunBatch(config, writeReport: false).report.outcome;
        Debug.Log(
            $"[SRPG][AI-Sim][QaMirror{(legacy ? "-Legacy" : "")}] w0={outcome.owner0WinRate:F3}, w1={outcome.owner1WinRate:F3}, " +
            $"draw={outcome.drawRate:F3}, avgR={outcome.averageRounds:F2}");

        // 측정값(2026-11-29, 300회): 10차까지 owner 0 승률 0.000(두 규칙 모두. 먼저 움직인 사격수가 전진했다가 첫 라운드에 쓰러짐).
        // 11차 기본값 0.027(평균 6.03라운드), 기존 방식 0.133(평균 9.68라운드). 맵 배치(owner 1이 가운데에 한 칸 가깝다)와
        // 행동 순서 때문에 고르게 나뉘지는 않고, 위험 회피 기준을 조금만 바꿔도 크게 흔들린다(계획 문서 18.2절).
        // 값은 고정하지 않고 "한쪽이 전부 이기지 않는다"와 "고착되지 않는다"만 본다.
        Assert.That(outcome.owner0WinRate, Is.GreaterThan(0f), "먼저 움직이는 진영이 한 판도 이기지 못했습니다.");
        Assert.That(outcome.drawRate, Is.LessThanOrEqualTo(0.10f), "무승부가 많습니다. 양쪽이 위험을 피하기만 하는지 확인하세요.");
    }

    // ── 테스트용 추가 조건 ───────────────────────────────────────────────────

    /// <summary>탈출: 조건 진영의 유닛이 (x, y)에 서면 성립한다. withHint면 목표 칸 힌트를 낸다.</summary>
    sealed class ExtractCondition : ISrpVictoryCondition, ISrpVictoryAiHintSource
    {
        readonly string type;
        readonly bool withHint;

        public ExtractCondition(string type, bool withHint)
        {
            this.type = type;
            this.withHint = withHint;
        }

        public string Type { get { return type; } }

        public string Describe(SrpBattleState state, SrpVictoryConditionData data, bool asDefeat)
        {
            return "탈출";
        }

        public bool IsMet(SrpBattleState state, SrpVictoryConditionData data, int owner, int progress)
        {
            var occupant = state.GetOccupant(data.x, data.y);
            return occupant != null && !occupant.eliminated && occupant.owner == owner;
        }

        public void CollectAiHints(SrpBattleState state, SrpVictoryConditionData data, List<SrpVictoryAiHint> hints)
        {
            if (withHint)
                hints.Add(new SrpVictoryAiHint { kind = SrpVictoryAiHintKind.ReachTile, owner = data.owner, x = data.x, y = data.y });
        }
    }

    /// <summary>요인 처치: 조건 진영의 상대가 대상 유닛(templateId)을 모두 잃으면 성립한다.</summary>
    sealed class VipCondition : ISrpVictoryCondition, ISrpVictoryAiHintSource
    {
        public string Type { get { return "p11_vip"; } }

        public string Describe(SrpBattleState state, SrpVictoryConditionData data, bool asDefeat)
        {
            return "요인 처치";
        }

        public bool IsMet(SrpBattleState state, SrpVictoryConditionData data, int owner, int progress)
        {
            foreach (var unit in state.Units)
            {
                if (unit != null && !unit.eliminated && unit.owner != owner && unit.templateId == data.targetId)
                    return false;
            }
            return true;
        }

        public void CollectAiHints(SrpBattleState state, SrpVictoryConditionData data, List<SrpVictoryAiHint> hints)
        {
            hints.Add(new SrpVictoryAiHint { kind = SrpVictoryAiHintKind.DefeatUnits, owner = data.owner, targetId = data.targetId });
        }
    }

    /// <summary>거점(판정은 하지 않는다): 거점 힌트만 낸다.</summary>
    sealed class ZoneCondition : ISrpVictoryCondition, ISrpVictoryAiHintSource
    {
        public string Type { get { return "p11_zone"; } }

        public string Describe(SrpBattleState state, SrpVictoryConditionData data, bool asDefeat)
        {
            return "거점";
        }

        public bool IsMet(SrpBattleState state, SrpVictoryConditionData data, int owner, int progress)
        {
            return false;
        }

        public void CollectAiHints(SrpBattleState state, SrpVictoryConditionData data, List<SrpVictoryAiHint> hints)
        {
            hints.Add(new SrpVictoryAiHint { kind = SrpVictoryAiHintKind.HoldZone, owner = data.owner, x = data.x, y = data.y, radius = data.radius });
        }
    }

    // ── 전장 구성 ────────────────────────────────────────────────────────────

    /// <summary>
    /// 후퇴 판단용 전장(12x5). 지휘관(3,2, HP 30, 권총 사거리 3, 이동 3)과 아군(0,0).
    /// 사격수 둘(9,2)(9,3)은 공격력 8(사격 HP 20), 사거리 4, 이동 2라 x >= 3의 칸을 한 차례에 쏠 수 있다.
    /// </summary>
    static SrpBattleState CreateRetreatState(
        out SrpUnitRuntime commander,
        out SrpUnitRuntime ally,
        out SrpUnitRuntime shooterA,
        bool commanderRule = true)
    {
        var state = CreateRuleState(width: 12, height: 5);
        state.VictoryRule.commanderKill = commanderRule;
        commander = AddUnit(state, id: 1, owner: 1, x: 3, y: 2, attackPower: 6, attackRange: 3, moveRange: 3, maxAmmo: 1, ammo: 1);
        commander.isCommander = true;
        ally = AddUnit(state, id: 2, owner: 1, x: 0, y: 0);
        shooterA = AddShooter(state, id: 3, x: 9, y: 2);
        AddShooter(state, id: 4, x: 9, y: 3);
        return state;
    }

    /// <summary>
    /// 사격 역할 위험 회피용 전장(12x5). 사격수(1,2, 사거리 4, 이동 3)와 앞에 설 근접 아군(0,0).
    /// 적 사격수 둘(9,2)(9,3)은 x >= 3의 칸을 한 차례에 쏠 수 있다(HP 40).
    /// </summary>
    internal static SrpBattleState CreateFragileState(out SrpUnitRuntime shooter, out SrpUnitRuntime frontLine)
    {
        var state = CreateRuleState(width: 12, height: 5);
        shooter = AddUnit(state, id: 1, owner: 1, x: 1, y: 2, attackPower: 8, attackRange: 4, moveRange: 3,
            weaponClass: SrpWeaponClass.Firearm, maxAmmo: 1, ammo: 1);
        frontLine = AddUnit(state, id: 2, owner: 1, x: 0, y: 0);
        AddShooter(state, id: 3, x: 9, y: 2);
        AddShooter(state, id: 4, x: 9, y: 3);
        return state;
    }

    /// <summary>
    /// HP 기준 위험 회피용 전장(12x5). 근접 유닛(1,2, 이동 4)과 앞에 설 근접 아군(0,0).
    /// 공격 대상(6,2)의 옆 칸은 모두 움직이지 않는 사격수(9,2, 사거리 4, 사격 HP 20)가 쏠 수 있는 칸이다.
    /// </summary>
    internal static SrpBattleState CreateLowHpState(out SrpUnitRuntime unit, out SrpUnitRuntime target)
    {
        var state = CreateRuleState(width: 12, height: 5);
        unit = AddUnit(state, id: 1, owner: 1, x: 1, y: 2, attackPower: 8, moveRange: 4);
        AddUnit(state, id: 2, owner: 1, x: 0, y: 0);
        target = AddUnit(state, id: 3, owner: 0, x: 6, y: 2);
        var shooter = AddShooter(state, id: 4, x: 9, y: 2);
        shooter.moveRange = 0;
        return state;
    }

    static SrpUnitRuntime AddShooter(SrpBattleState state, int id, int x, int y)
    {
        return AddUnit(state, id: id, owner: 0, x: x, y: y, attackPower: 8, attackRange: 4, moveRange: 2,
            weaponClass: SrpWeaponClass.Firearm, maxAmmo: 1, ammo: 1);
    }

    internal static int Chebyshev(int ax, int ay, int bx, int by)
    {
        return Mathf.Max(Mathf.Abs(ax - bx), Mathf.Abs(ay - by));
    }

    /// <summary>승리 조건 목록과 패배 조건 목록을 건 빈 맵.</summary>
    static SrpBattleState CreateRuleState(
        SrpVictoryConditionData[] victory = null,
        SrpVictoryConditionData[] defeat = null,
        int width = 9,
        int height = 5)
    {
        var walk = new bool[width * height];
        for (int i = 0; i < walk.Length; i++)
            walk[i] = true;
        return SrpBattleState.FromMap(new SrpMapFileV1
        {
            width = width,
            height = height,
            walkable = walk,
            playerOrder = new[] { 0, 1 },
            victory = new SrpVictoryRuleData
            {
                conditions = victory ?? new SrpVictoryConditionData[0],
                defeatConditions = defeat ?? new SrpVictoryConditionData[0],
            },
        });
    }

    /// <summary>AI 테스트용 유닛(8차 테스트와 같은 기본값). 총이 없는 근접 유닛이 기본이고 반응(RP)은 0이다.</summary>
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
            stance = SrpStance.Defensive,
        };
        state.Units.Add(unit);
        state.RebuildEngagements();
        return unit;
    }
}
