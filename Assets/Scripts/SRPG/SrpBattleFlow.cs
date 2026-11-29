using System.Collections.Generic;
using UnityEngine;

public enum SrpAttackSource
{
    Basic,
    Opportunity,
    Overwatch,
}

/// <summary>
/// 전투 진행 중 일어난 일을 받아 가는 창구. 런타임은 로그/연출에 쓰고, 시뮬레이션은 null을 넘긴다.
/// 규칙 결과는 바꾸지 못한다.
/// </summary>
public interface ISrpBattleFlowObserver
{
    /// <summary>규칙 처리 중 나온 로그(패시브 발동, 스킬 피해 등).</summary>
    void OnRuleLog(string line);

    void OnMoved(SrpUnitRuntime mover, int cost, bool disengaged);

    /// <summary>기본 공격/기회공격/경계사격 1회가 패시브까지 처리된 직후.</summary>
    void OnAttackResolved(
        SrpAttackSource source,
        SrpUnitRuntime attacker,
        SrpUnitRuntime defender,
        SrpCombatResolver.AttackOutcome outcome);

    /// <summary>공격으로 유닛이 전장에서 제거된 직후.</summary>
    void OnUnitDied(SrpAttackSource source, SrpUnitRuntime unit);
}

public struct SrpReactionResult
{
    public bool triggered;
    public SrpAttackSource source;
    public SrpUnitRuntime reactor;
    public SrpCombatResolver.AttackOutcome outcome;
    public bool targetDied;
}

public struct SrpMoveResult
{
    public int cost;
    /// <summary>이 이동에 쓴 AP. 기존 방식과 짧은 이동은 1, 긴 이동은 2.</summary>
    public int apCost;
    /// <summary>짧은 이동/긴 이동 규칙의 긴 이동이었는가.</summary>
    public bool longMove;
    public bool disengaged;
    public SrpReactionResult opportunity;
    public SrpReactionResult overwatch;
    public bool moverDied;
    /// <summary>이 행동으로 활성화가 강제로 끝났는가(사망, PG 붕괴, 긴 이동 뒤 종료 설정).</summary>
    public bool activationEnded;
}

public struct SrpBasicAttackResult
{
    public bool executed;
    public SrpCombatResolver.AttackOutcome outcome;
    public bool defenderDied;
    public SrpReactionResult overwatch;
    public bool attackerDied;
    /// <summary>이 행동으로 활성화가 끝났는가(사망, PG 붕괴, AP 소진).</summary>
    public bool activationEnded;
}

public struct SrpSkillUseResult
{
    public bool executed;
    public int targetHpDamage;
    public int targetPgDamage;
    public SrpReactionResult overwatch;
    public bool casterDied;
    /// <summary>이 행동으로 활성화가 끝났는가(사망, PG 붕괴, 활성화 종료 스킬).</summary>
    public bool activationEnded;
}

public struct SrpAiStepResult
{
    /// <summary>행동이 규칙상 실행됐는가. false면 상태는 바뀌지 않았다.</summary>
    public bool executed;
    public SrpEnemyAiActionType type;
    public SrpMoveResult move;
    public SrpBasicAttackResult attack;
    public SrpSkillUseResult skill;
    /// <summary>엄폐 행동이 쓴 엄폐물/엄폐 벽의 칸.</summary>
    public int coverX;
    public int coverY;
    /// <summary>상호작용 행동이 활성화한 포인트.</summary>
    public SrpInteractionPointData interaction;
    public bool activationEnded;
}

/// <summary>
/// 전투 진행 규칙(순수 로직). 라운드 시작, 활성화 시작, 이동/기본 공격/스킬/재장전과
/// 그에 따른 기회공격·경계사격 반응을 한곳에서 처리한다.
/// 런타임(SrpGameController)과 AI 시뮬레이션(SrpBattleSimRunner)이 같은 함수를 호출하므로
/// 두 쪽의 전투 흐름이 어긋나지 않는다. 화면 갱신, 되감기, 입력 검증은 컨트롤러 몫이다.
/// </summary>
public static class SrpBattleFlow
{
    /// <summary>
    /// AI가 한 활성화에서 고를 수 있는 행동 수 상한(무한 반복 방지).
    /// AP를 쓰지 않는 행동(태세, 방향, 오버클럭)도 한 번으로 센다.
    /// </summary>
    public const int MaxAiActionsPerActivation = 12;

    /// <summary>라운드 시작: 행동 순서 구성, 스킬 자원 틱, AP/RP/경계태세 등 라운드 자원 초기화.</summary>
    public static void StartRound(SrpBattleState state)
    {
        state.RoundQueue.Clear();
        state.RebuildEngagements();
        state.RoundQueue.AddRange(SrpTurnOrder.BuildRoundQueue(state));
        foreach (var unit in state.Units)
        {
            if (unit == null || unit.eliminated)
                continue;
            SrpSkills.TickSkillResourcesForUnit(unit, state);
            // 지속시간이 끝난 전투 태그를 지운다.
            unit.ExpireCombatTags(state.RoundNumber);
        }
        SrpTurnOrder.ResetRoundResources(state);
        state.RebuildEngagements();
        SrpVisibility.RefreshMemory(state);
    }

    /// <summary>
    /// 라운드 종료: 마지막 활성화가 끝난 뒤, 다음 라운드를 시작하기 전에 한 번 부른다.
    /// 끝난 라운드 수와 라운드마다 쌓는 승리 조건(거점 유지 등)의 진행도를 갱신한다.
    /// 호출한 쪽은 이어서 승패를 판정해야 한다(N라운드 버티기는 라운드가 끝나는 순간 성립한다).
    /// </summary>
    public static void EndRound(SrpBattleState state)
    {
        SrpVictory.OnRoundEnded(state);
    }

    /// <summary>
    /// 새 활성화 시작: 턴 시작 패시브(라운드당 1회)와 활성화 플래그 초기화. 이번 활성화의 이동력을 돌려준다.
    /// 이동력은 기존 방식(Legacy)의 이동력 풀이다. 짧은 이동/긴 이동 규칙에서는 남은 이동 횟수(유닛 상태)로 판단하고
    /// 이 값은 줄지 않는다. 그로기 회복으로 활성화를 잃는 경우는 SrpTurnOrder.TryConsumeActivationForGroggyRecovery가 먼저 처리한다.
    /// </summary>
    public static int BeginActivation(SrpBattleState state, SrpUnitRuntime unit, System.Action<string> log)
    {
        if (!unit.passiveAppliedThisTurn)
        {
            SrpSkills.TryApplyPassiveTurnStart(unit, state, log);
            unit.passiveAppliedThisTurn = true;
        }
        unit.hasMovedThisActivation = false;
        unit.movesThisActivation = 0;
        unit.hasAttackedThisActivation = false;
        unit.hasUsedSkillThisActivation = false;
        unit.hasReloadedThisActivation = false;
        SrpVisibility.RefreshMemory(state);
        return Mathf.Max(0, unit.moveRange);
    }

    // ── 이동 규칙(10차) ──────────────────────────────────────────────────────
    // 기존 방식(Legacy): 남은 이동력(remainingMove) 안의 칸, 이동마다 AP 1, 횟수 제한 없음.
    // 짧은 이동/긴 이동(ShortLong): 비용 moveRange 이하 칸은 짧은 이동(AP 1), moveRange × 배수 이하 칸은 긴 이동(AP 2).
    // 활성화당 이동 횟수 제한이 있고, 긴 이동은 AP가 2 이상일 때만 고를 수 있다. remainingMove는 쓰지 않는다.
    // 공격(AP 1) 뒤에 남은 AP 1로 짧은 이동은 할 수 있고 긴 이동은 못 한다(공격 후 행동 규칙 Q3와 같은 원리).

    /// <summary>상태의 이동 규칙. 지정되지 않았으면 기본 규칙.</summary>
    public static SrpMoveRule GetMoveRule(SrpBattleState state)
    {
        return state != null && state.MoveRule != null ? state.MoveRule : DefaultMoveRule;
    }

    static readonly SrpMoveRule DefaultMoveRule = SrpMoveRule.CreateDefault();

    /// <summary>지금 이동할 수 있는가(AP, 남은 이동력 또는 남은 이동 횟수).</summary>
    public static bool CanMoveNow(SrpBattleState state, SrpUnitRuntime unit, int remainingMove)
    {
        if (unit == null || unit.eliminated || unit.actionPoints <= 0)
            return false;
        var rule = GetMoveRule(state);
        if (rule.IsLegacy)
            return remainingMove > 0;
        return unit.movesThisActivation < rule.MovesPerActivation
            && unit.actionPoints >= SrpMoveRule.ShortMoveApCost
            && rule.ShortRange(unit) > 0;
    }

    /// <summary>이번 활성화에 남은 이동 횟수. 기존 방식은 횟수 제한이 없어 -1.</summary>
    public static int GetMovesLeft(SrpBattleState state, SrpUnitRuntime unit)
    {
        var rule = GetMoveRule(state);
        if (rule.IsLegacy || unit == null)
            return -1;
        return Mathf.Max(0, rule.MovesPerActivation - unit.movesThisActivation);
    }

    /// <summary>
    /// 지금 이동 한 번으로 쓸 수 있는 최대 이동 비용. 이동할 수 없으면 0.
    /// 기존 방식은 남은 이동력, 짧은 이동/긴 이동은 AP가 2 이상이면 긴 이동 거리, 아니면 짧은 이동 거리.
    /// </summary>
    public static int GetMoveReach(SrpBattleState state, SrpUnitRuntime unit, int remainingMove)
    {
        if (!CanMoveNow(state, unit, remainingMove))
            return 0;
        var rule = GetMoveRule(state);
        if (rule.IsLegacy)
            return remainingMove;
        return unit.actionPoints >= SrpMoveRule.LongMoveApCost ? rule.LongRange(unit) : rule.ShortRange(unit);
    }

    /// <summary>
    /// reach 이하 이동 비용 중 짧은 이동(AP 1)으로 가는 부분의 상한. 기존 방식은 모든 이동이 AP 1이라 reach 그대로다.
    /// </summary>
    public static int GetShortMoveReach(SrpBattleState state, SrpUnitRuntime unit, int reach)
    {
        var rule = GetMoveRule(state);
        if (rule.IsLegacy)
            return reach;
        return Mathf.Min(reach, rule.ShortRange(unit));
    }

    /// <summary>지금 이동으로 갈 수 있는 칸 → 이동 비용. 짧은 이동 칸과 긴 이동 칸이 함께 들어 있다.</summary>
    public static Dictionary<Vector2Int, int> GetMoveCosts(SrpBattleState state, SrpUnitRuntime unit, int remainingMove)
    {
        int reach = GetMoveReach(state, unit, remainingMove);
        if (reach <= 0)
            return new Dictionary<Vector2Int, int>();
        return SrpPathfinder.GetReachableWithCosts(state, unit, reach);
    }

    /// <summary>이동 비용 cost인 칸으로 가는 이동이 긴 이동인가. 기존 방식에는 긴 이동이 없다.</summary>
    public static bool IsLongMove(SrpBattleState state, SrpUnitRuntime unit, int cost)
    {
        var rule = GetMoveRule(state);
        return !rule.IsLegacy && cost > rule.ShortRange(unit);
    }

    /// <summary>이동 비용 cost인 칸으로 가는 이동의 AP 소모. 기존 방식과 짧은 이동은 1, 긴 이동은 2.</summary>
    public static int GetMoveApCost(SrpBattleState state, SrpUnitRuntime unit, int cost)
    {
        return IsLongMove(state, unit, cost) ? SrpMoveRule.LongMoveApCost : SrpMoveRule.ShortMoveApCost;
    }

    /// <summary>
    /// 다음 차례에 이동 한 번으로 설 수 있는 최대 거리(AP를 다 받았다고 본다). 공격까지 하는 위협은 이 값이 아니라
    /// 짧은 이동 거리(moveRange)로 본다. AI가 상대의 도달 조건 위협을 어림할 때 쓴다.
    /// </summary>
    public static int GetMaxMoveDistance(SrpBattleState state, SrpUnitRuntime unit)
    {
        if (unit == null)
            return 0;
        var rule = GetMoveRule(state);
        if (rule.IsLegacy || unit.maxActionPoints < SrpMoveRule.LongMoveApCost)
            return Mathf.Max(0, unit.moveRange);
        return rule.LongRange(unit);
    }

    /// <summary>
    /// 이동 1회. AP는 기존 방식과 짧은 이동이 1, 긴 이동이 2(이동 비용으로 정해진다). 교전에서 벗어나면 기회공격을,
    /// 그 뒤 살아 있으면 경계사격을 받는다. 긴 이동 뒤 종료 설정이면 활성화가 끝난다.
    /// 목적지와 비용 검증은 호출자가 한다(GetMoveCosts의 칸과 비용을 넘긴다).
    /// </summary>
    public static SrpMoveResult Move(
        SrpBattleState state,
        SrpUnitRuntime mover,
        int x,
        int y,
        int cost,
        ISrpBattleFlowObserver observer)
    {
        var result = new SrpMoveResult
        {
            cost = cost,
            apCost = GetMoveApCost(state, mover, cost),
            longMove = IsLongMove(state, mover, cost),
        };
        bool wasEngaged = state.IsUnitEngaged(mover.id);
        var previousEngagers = state.GetEngagedEnemyIds(mover.id);

        mover.anchorX = x;
        mover.anchorY = y;
        mover.ClearCover();
        state.RebuildEngagements();
        // 안개(12차): 도착하는 순간 보이는 것을 기억에 남긴다. 반응 사격 뒤에 한 번 더 갱신한다.
        SrpVisibility.RefreshMemory(state);
        result.disengaged = wasEngaged && !state.IsUnitEngaged(mover.id);
        mover.actionPoints = Mathf.Max(0, mover.actionPoints - result.apCost);
        mover.hasMovedThisActivation = true;
        mover.movesThisActivation++;
        observer?.OnMoved(mover, cost, result.disengaged);

        if (result.disengaged)
            result.opportunity = ResolveOpportunityAttack(state, mover, previousEngagers, observer);
        if (!result.opportunity.targetDied)
            result.overwatch = ResolveOverwatchAgainst(state, mover, observer);

        result.moverDied = result.opportunity.targetDied || result.overwatch.targetDied;
        result.activationEnded = result.moverDied || mover.eliminated || mover.IsPgBroken
            || (result.longMove && GetMoveRule(state).endActivationAfterLongMove);
        SrpVisibility.RefreshMemory(state);
        return result;
    }

    /// <summary>이동 비용 cost를 쓴 뒤의 남은 이동력. 기존 방식만 줄어들고, 짧은 이동/긴 이동은 횟수로 제한하므로 그대로다.</summary>
    public static int RemainingMoveAfter(SrpBattleState state, int remainingMove, int cost)
    {
        if (!GetMoveRule(state).IsLegacy)
            return remainingMove;
        return Mathf.Max(0, remainingMove - cost);
    }

    /// <summary>
    /// 기본 공격 1회(AP 1, 활성화당 1회). 탄약이 없으면 실행하지 않는다.
    /// 공격 후 공격자는 경계사격을 받을 수 있다. 공격 가능 여부(CanAttack)는 호출자가 확인한다.
    /// </summary>
    public static SrpBasicAttackResult BasicAttack(
        SrpBattleState state,
        SrpUnitRuntime attacker,
        SrpUnitRuntime defender,
        ISrpBattleFlowObserver observer)
    {
        var result = new SrpBasicAttackResult();
        var attackKind = SrpCombatResolver.ResolveBasicAttackKind(state, attacker, defender);
        if (!SrpCombatResolver.SpendAmmoForBasicAttack(attackKind, attacker))
            return result;

        result.executed = true;
        if (attackKind == SrpBasicAttackKind.Firearm)
            SrpFirearmAim.TurnShooterTowardTarget(attacker, defender);
        var outcome = SrpCombatResolver.ApplyAttack(state, attacker, defender);
        ApplyAttackPassives(state, attacker, defender, outcome, observer);
        attacker.hasAttackedThisActivation = true;
        attacker.actionPoints = Mathf.Max(0, attacker.actionPoints - 1);
        observer?.OnAttackResolved(SrpAttackSource.Basic, attacker, defender, outcome);
        result.outcome = outcome;
        result.defenderDied = RemoveIfDied(state, SrpAttackSource.Basic, defender, outcome, observer);

        result.overwatch = ResolveOverwatchAgainst(state, attacker, observer);
        result.attackerDied = result.overwatch.targetDied;
        SrpVisibility.RefreshMemory(state);
        result.activationEnded = result.attackerDied
            || attacker.eliminated
            || attacker.actionPoints <= 0
            || attacker.IsPgBroken;
        return result;
    }

    /// <summary>
    /// 대상 지정 액티브 스킬 1회(AP 1). 사용 후 시전자는 경계사격을 받을 수 있다.
    /// 사용 가능 여부와 사거리는 호출자가 확인한다.
    /// </summary>
    public static SrpSkillUseResult UseSkill(
        SrpBattleState state,
        SrpUnitRuntime caster,
        SrpSkillData data,
        SrpSkillRuntime runtime,
        int targetX,
        int targetY,
        ISrpBattleFlowObserver observer)
    {
        var result = new SrpSkillUseResult { executed = true };
        // 범위 스킬은 여러 유닛에 닿으므로, 효과 대상 전체의 HP/PG 감소를 합산한다.
        var affected = SrpSkills.GetSkillAffectedUnits(data, caster, targetX, targetY, state);
        var hpBefore = new int[affected.Count];
        var pgBefore = new int[affected.Count];
        for (int i = 0; i < affected.Count; i++)
        {
            hpBefore[i] = Mathf.Max(0, affected[i].hp);
            pgBefore[i] = Mathf.Max(0, affected[i].pg);
        }

        SrpSkills.ResolveActiveSkill(data, runtime, caster, targetX, targetY, state, RuleLog(observer));
        for (int i = 0; i < affected.Count; i++)
        {
            if (affected[i] == caster)
                continue;
            result.targetHpDamage += Mathf.Max(0, hpBefore[i] - Mathf.Max(0, affected[i].hp));
            result.targetPgDamage += Mathf.Max(0, pgBefore[i] - Mathf.Max(0, affected[i].pg));
        }
        caster.hasUsedSkillThisActivation = true;
        caster.actionPoints = Mathf.Max(0, caster.actionPoints - 1);

        result.overwatch = ResolveOverwatchAgainst(state, caster, observer);
        result.casterDied = result.overwatch.targetDied;
        // 밀치기 등 스킬로 유닛이 움직였을 수 있다.
        SrpVisibility.RefreshMemory(state);
        result.activationEnded = result.casterDied
            || caster.eliminated
            || data.endsActivation
            || caster.IsPgBroken;
        return result;
    }

    /// <summary>
    /// 태세를 바꿀 수 있는가. 태세는 활성화의 첫 행동 전까지만 고를 수 있다(기준서 §4).
    /// 플레이어 조작(SrpGameController)과 적 AI가 같은 조건을 쓴다.
    /// </summary>
    public static bool CanChangeStance(SrpUnitRuntime unit)
    {
        return unit != null
            && !unit.eliminated
            && !unit.hasMovedThisActivation
            && !unit.hasAttackedThisActivation
            && !unit.hasUsedSkillThisActivation
            && !unit.hasReloadedThisActivation
            && !unit.overwatchArmed
            // 엄폐/상호작용처럼 전용 플래그가 없는 AP 행동 뒤에도 태세를 바꿀 수 없게 한다.
            && unit.actionPoints >= unit.maxActionPoints;
    }

    /// <summary>재장전 1회(AP 1). 장전할 수 없으면 false이고 상태는 그대로다.</summary>
    public static bool Reload(SrpUnitRuntime unit)
    {
        if (unit == null || !unit.ReloadAmmo())
            return false;
        unit.actionPoints = Mathf.Max(0, unit.actionPoints - 1);
        unit.hasReloadedThisActivation = true;
        return true;
    }

    /// <summary>엄폐할 수 있는가: AP가 있고, 아직 엄폐 중이 아니며, 옆에 엄폐물이나 엄폐 벽이 있다.</summary>
    public static bool CanTakeCover(SrpBattleState state, SrpUnitRuntime unit)
    {
        return state != null
            && unit != null
            && !unit.eliminated
            && unit.actionPoints > 0
            && !unit.coverActive
            && state.HasAdjacentCover(unit);
    }

    /// <summary>엄폐 1회(AP 1). 엄폐는 이동하기 전까지 유지된다. 엄폐할 수 없으면 false이고 상태는 그대로다.</summary>
    public static bool TakeCover(SrpBattleState state, SrpUnitRuntime unit, out int coverX, out int coverY)
    {
        coverX = 0;
        coverY = 0;
        if (!CanTakeCover(state, unit) || !state.TryGetAdjacentCover(unit, out coverX, out coverY))
            return false;

        unit.SetCover(state.RoundNumber, coverX, coverY);
        unit.actionPoints = Mathf.Max(0, unit.actionPoints - 1);
        return true;
    }

    /// <summary>교전에서 벗어난 유닛에게, 직전에 교전하던 적 한 명이 기회공격을 한다.</summary>
    public static SrpReactionResult ResolveOpportunityAttack(
        SrpBattleState state,
        SrpUnitRuntime mover,
        List<int> previousEngagers,
        ISrpBattleFlowObserver observer)
    {
        var result = new SrpReactionResult { source = SrpAttackSource.Opportunity };
        if (mover == null || mover.eliminated || previousEngagers == null)
            return result;

        var attacker = FindOpportunityAttacker(state, mover, previousEngagers);
        if (attacker == null)
            return result;
        if (!SrpCombatResolver.TryApplyOpportunityAttack(state, attacker, mover, out var outcome))
            return result;

        return FinishReaction(state, result, attacker, mover, outcome, observer);
    }

    /// <summary>행동한 유닛에게 경계태세를 예약한 적 한 명이 경계사격을 한다.</summary>
    public static SrpReactionResult ResolveOverwatchAgainst(
        SrpBattleState state,
        SrpUnitRuntime target,
        ISrpBattleFlowObserver observer)
    {
        var result = new SrpReactionResult { source = SrpAttackSource.Overwatch };
        if (target == null || target.eliminated)
            return result;

        var watcher = SrpOverwatch.SelectTriggerWatcher(state, target);
        if (watcher == null)
            return result;
        if (!SrpOverwatch.TryTrigger(state, watcher, target, out var outcome))
            return result;

        return FinishReaction(state, result, watcher, target, outcome, observer);
    }

    public static SrpUnitRuntime FindOpportunityAttacker(
        SrpBattleState state,
        SrpUnitRuntime mover,
        List<int> previousEngagers)
    {
        foreach (int enemyId in previousEngagers)
        {
            var enemy = state.FindUnitById(enemyId);
            if (enemy == null || enemy.eliminated || enemy.owner == mover.owner)
                continue;
            if (enemy.reactionPoints <= 0 || enemy.IsPgBroken)
                continue;
            if (state.Engagements.TryGetValue(mover.id, out var current) && current.Contains(enemy.id))
                continue;
            return enemy;
        }

        return null;
    }

    /// <summary>
    /// AI가 고른 행동 하나를 검증하고 실행한다. 런타임 적 AI와 시뮬레이션이 같이 쓴다.
    /// 실행할 수 없는 행동이면 executed가 false이고 상태는 바뀌지 않는다.
    /// </summary>
    public static SrpAiStepResult ExecuteAiAction(
        SrpBattleState state,
        SrpUnitRuntime unit,
        SrpEnemyAiAction action,
        ref int remainingMove,
        ISrpBattleFlowObserver observer)
    {
        var step = new SrpAiStepResult { type = action.type };
        if (state == null || unit == null || unit.eliminated || unit.actionPoints <= 0)
            return step;

        switch (action.type)
        {
            case SrpEnemyAiActionType.Move:
            {
                // 도착 칸이 짧은 이동 범위인지 긴 이동 범위인지에 따라 AP를 쓴다(Move가 비용으로 정한다).
                var costs = GetMoveCosts(state, unit, remainingMove);
                if (!costs.TryGetValue(new Vector2Int(action.x, action.y), out int moveCost))
                    return step;
                remainingMove = RemainingMoveAfter(state, remainingMove, moveCost);
                step.move = Move(state, unit, action.x, action.y, moveCost, observer);
                step.executed = true;
                step.activationEnded = step.move.activationEnded;
                return step;
            }
            case SrpEnemyAiActionType.Attack:
            {
                var target = state.FindUnitById(action.targetUnitId);
                if (unit.hasAttackedThisActivation || target == null || target.eliminated
                    || !SrpCombatResolver.CanAttack(state, unit, target))
                    return step;
                step.attack = BasicAttack(state, unit, target, observer);
                step.executed = step.attack.executed;
                step.activationEnded = step.attack.activationEnded;
                return step;
            }
            case SrpEnemyAiActionType.Reload:
            {
                step.executed = Reload(unit);
                return step;
            }
            case SrpEnemyAiActionType.UseSkill:
            {
                // 대상은 칸으로 받는다(범위 스킬은 빈 칸을 중심으로 쓸 수 있다). 스킬은 활성화당 1회다.
                if (unit.hasUsedSkillThisActivation
                    || !TryGetUsableSkill(state, unit, action.skillId, out var data, out var runtime)
                    || !SrpSkills.CanTargetTile(data, unit, action.x, action.y, state))
                    return step;
                step.skill = UseSkill(state, unit, data, runtime, action.x, action.y, observer);
                step.executed = true;
                step.activationEnded = step.skill.activationEnded;
                return step;
            }
            case SrpEnemyAiActionType.Overwatch:
            {
                // 경계태세 예약은 그 활성화의 마지막 행동이다.
                step.executed = SrpOverwatch.Arm(state, unit);
                step.activationEnded = step.executed;
                return step;
            }
            case SrpEnemyAiActionType.TakeCover:
            {
                step.executed = TakeCover(state, unit, out step.coverX, out step.coverY);
                return step;
            }
            case SrpEnemyAiActionType.Interact:
            {
                step.executed = state.TryResolveInteractionAction(unit, out step.interaction);
                return step;
            }
            case SrpEnemyAiActionType.Overclock:
            {
                // AP를 쓰지 않는다. 안정도(FH)가 모자라거나 얻을 것이 없으면 실행하지 않는다.
                if (!TryGetSkill(state, unit, action.skillId, out var data, out var runtime))
                    return step;
                step.executed = SrpSkills.TryOverclockSkill(unit, data, runtime, RuleLog(observer));
                return step;
            }
            case SrpEnemyAiActionType.SetStance:
            {
                if (!CanChangeStance(unit) || unit.stance == action.stance)
                    return step;
                unit.stance = action.stance;
                step.executed = true;
                return step;
            }
            case SrpEnemyAiActionType.SetFacing:
            {
                if (unit.facing == action.facing)
                    return step;
                unit.facing = action.facing;
                step.executed = true;
                return step;
            }
            default:
                return step;
        }
    }

    /// <summary>유닛이 가진 액티브 스킬을 id로 찾고 지금 쓸 수 있는지(쿨다운/충전) 확인한다.</summary>
    public static bool TryGetUsableSkill(
        SrpBattleState state,
        SrpUnitRuntime unit,
        string skillId,
        out SrpSkillData data,
        out SrpSkillRuntime runtime)
    {
        return TryGetSkill(state, unit, skillId, out data, out runtime)
            && SrpSkills.CanUseActiveSkill(data, runtime);
    }

    /// <summary>유닛이 가진 스킬을 id로 찾는다. 지금 쓸 수 있는지는 보지 않는다.</summary>
    static bool TryGetSkill(
        SrpBattleState state,
        SrpUnitRuntime unit,
        string skillId,
        out SrpSkillData data,
        out SrpSkillRuntime runtime)
    {
        data = null;
        runtime = null;
        if (string.IsNullOrEmpty(skillId) || unit.skillRuntimes == null
            || !state.SkillLookup.TryGetValue(skillId, out data))
            return false;

        foreach (var candidate in unit.skillRuntimes)
        {
            if (candidate != null && candidate.skillId == skillId)
            {
                runtime = candidate;
                break;
            }
        }
        return runtime != null;
    }

    static SrpReactionResult FinishReaction(
        SrpBattleState state,
        SrpReactionResult result,
        SrpUnitRuntime reactor,
        SrpUnitRuntime target,
        SrpCombatResolver.AttackOutcome outcome,
        ISrpBattleFlowObserver observer)
    {
        result.triggered = true;
        result.reactor = reactor;
        result.outcome = outcome;
        ApplyAttackPassives(state, reactor, target, outcome, observer);
        observer?.OnAttackResolved(result.source, reactor, target, outcome);
        result.targetDied = RemoveIfDied(state, result.source, target, outcome, observer);
        return result;
    }

    static void ApplyAttackPassives(
        SrpBattleState state,
        SrpUnitRuntime attacker,
        SrpUnitRuntime defender,
        SrpCombatResolver.AttackOutcome outcome,
        ISrpBattleFlowObserver observer)
    {
        var log = RuleLog(observer);
        SrpSkills.OnAttackResolved(attacker, defender, outcome, state, log);
        if (outcome.damageToHp > 0 || outcome.damageToPg > 0)
            SrpSkills.OnTakeDamage(defender, state, log);
    }

    static bool RemoveIfDied(
        SrpBattleState state,
        SrpAttackSource source,
        SrpUnitRuntime defender,
        SrpCombatResolver.AttackOutcome outcome,
        ISrpBattleFlowObserver observer)
    {
        if (!outcome.defenderDied)
            return false;
        state.RemoveUnit(defender);
        state.RebuildEngagements();
        observer?.OnUnitDied(source, defender);
        return true;
    }

    static System.Action<string> RuleLog(ISrpBattleFlowObserver observer)
    {
        if (observer == null)
            return null;
        return observer.OnRuleLog;
    }
}
