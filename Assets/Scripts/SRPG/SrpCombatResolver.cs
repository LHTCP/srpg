using UnityEngine;

/// <summary>
/// AP → HP, 자세, 그로기, 처단.
/// </summary>
public static class SrpCombatResolver
{
    const int ExecutionBonusDamage = 6;
    // 총기 HP 피해 = 공격력 x 2 + 4. 근접은 HP 공격력/4(최소 1), PG 공격력(공격 태세 +1).
    const int FirearmHpFlatBonus = 4;
    // 권총(부무장) 사격의 HP 피해: 공격력 + 4. 소총(공격력 x 2 + 4)보다 약하다. 브릿지 값(Q18).
    const int PistolHpFlatBonus = 4;
    // 상시 감쇠(수비 태세, 수비 지속 완충)는 PG 전용이다. HP 감쇠는 RP를 쓰는 Guard,
    // 탱커 특성(다중 교전, 완벽한 수비), 엄폐에만 둔다(RQ-004, 계획 문서 Q5).
    const int DefensiveStanceGrd = 2;
    const int GuardReactionDef = 2;
    const int GuardReactionGrd = 2;
    const int SustainedDefenseGrd = 2;
    const int TankMultiEngagementDef = 1;
    const int TankMultiEngagementGrd = 1;
    const int CoverDef = 2;
    const int CoverGrd = 1;
    const int DodgeSuccessChancePercent = 50;
    // 회피 가중치(TBD-003, 브릿지 값, Q18). 기준 성공률에 방향과 속도 차이를 더하고 하한/상한 안으로 자른다.
    const int DodgeSidePenaltyPercent = 15;
    const int DodgeRearPenaltyPercent = 30;
    const int DodgeSpeedWeightPercent = 2;
    const int DodgeMinChancePercent = 10;
    const int DodgeMaxChancePercent = 80;
    const int SideAttackHpBonus = 1;
    const int SideAttackPgBonus = 1;
    const int BackAttackHpBonus = 2;
    const int BackAttackPgBonus = 2;
    const float DirectionalArcDotThreshold = 0.7071067f;
    const int FirearmHpToPgSpilloverPercent = 33;
    const int LowHpPgVulnerabilityThresholdPercent = 50;
    const int CriticalHpPgVulnerabilityThresholdPercent = 25;
    const int LowHpPgVulnerabilityBonusPercent = 25;
    const int CriticalHpPgVulnerabilityBonusPercent = 50;
    const int ParryCounterPgDamage = 8;
    // 패링으로 붙는 균형 붕괴는 다음 라운드가 끝날 때까지 유지한다(스킬 태그의 duration 1과 같다).
    const int ParryBalanceBrokenDurationRounds = 1;
    const int MarkedPgBonus = 2;
    const int BalanceBrokenPgBonus = 4;
    const int KillOrderHpBonus = 2;
    const int KillOrderPgBonus = 2;
    const SrpCombatTag ConsumableCombatTags =
        SrpCombatTag.Marked | SrpCombatTag.BalanceBroken | SrpCombatTag.KillOrder;

    public struct AttackOutcome
    {
        public SrpBasicAttackKind basicAttackKind;
        public int rawDamageToPg;
        public int rawDamageToHp;
        public int damageToPg;
        public int damageToHp;
        public int reducedHpByDef;
        public int reducedPgByGrd;
        public int reducedPgBySustainedDefense;
        /// <summary>수비 태세·지속 완충의 PG 감쇠 중 아직 쓰이지 않은 몫. 총기 파급 PG를 줄이는 데 쓴다.</summary>
        public int stanceGrdRemaining;
        public int reducedHpByTank;
        public int reducedPgByTank;
        public int reducedHpByCover;
        public int reducedPgByCover;
        public int coverGrdCapacity;
        public int reducedHpByPerfectDefense;
        public int firearmPgSpillover;
        public int bonusPgFromLowHpVulnerability;
        public int bonusHpFromCombatTags;
        public int bonusPgFromCombatTags;
        public SrpCombatTag consumedCombatTags;
        public int parryCounterDamageToPg;
        public SrpReactionKind reactionKind;
        public bool reactionSpentRp;
        public bool sustainedDefenseBufferApplied;
        public bool tankMultiEngagementBufferApplied;
        public bool coverBufferApplied;
        public bool perfectDefenseApplied;
        public bool combatTagBonusApplied;
        public bool lowHpPgVulnerabilityApplied;
        public bool parryAppliedBalanceBreak;
        public bool parryCounterBecameGroggy;
        public bool pgBreakGuardApplied;
        public bool wasDodged;
        public bool dodgeFailed;
        public bool wasParried;
        public bool wasExecution;
        public bool defenderDied;
        public bool becameGroggy;
    }

    public static bool CanAttack(SrpBattleState state, SrpUnitRuntime attacker, SrpUnitRuntime defender)
    {
        if (state == null || attacker == null || defender == null)
            return false;
        if (attacker.eliminated || defender.eliminated)
            return false;
        if (attacker.owner == defender.owner)
            return false;
        // 안개(12차): 공격자 진영이 보지 못하는 적은 기본 공격 대상으로 고를 수 없다. 안개가 꺼져 있으면 늘 보인다.
        if (!SrpVisibility.IsUnitVisibleTo(state, attacker.owner, defender))
            return false;
        int dist = state.ChebyshevAnchor(attacker, defender);
        var kind = ResolveBasicAttackKind(dist);
        if (kind == SrpBasicAttackKind.Melee)
            return true;
        return dist <= attacker.attackRange
            && HasAmmoForBasicAttack(kind, attacker)
            && SrpFirearmAim.CanBasicAttack(state, attacker, defender, out _);
    }

    public static SrpBasicAttackKind ResolveBasicAttackKind(SrpBattleState state, SrpUnitRuntime attacker, SrpUnitRuntime defender)
    {
        if (state != null && attacker != null && defender != null)
            return ResolveBasicAttackKind(state.ChebyshevAnchor(attacker, defender));

        return attacker != null && attacker.weaponClass == SrpWeaponClass.Firearm
            ? SrpBasicAttackKind.Firearm
            : SrpBasicAttackKind.Melee;
    }

    public static SrpBasicAttackKind ResolveBasicAttackKind(int chebyshevDistance)
    {
        return chebyshevDistance <= 1 ? SrpBasicAttackKind.Melee : SrpBasicAttackKind.Firearm;
    }

    public static bool HasAmmoForBasicAttack(SrpBattleState state, SrpUnitRuntime attacker, SrpUnitRuntime defender)
    {
        return HasAmmoForBasicAttack(ResolveBasicAttackKind(state, attacker, defender), attacker);
    }

    public static bool HasAmmoForBasicAttack(SrpBasicAttackKind kind, SrpUnitRuntime attacker)
    {
        if (kind != SrpBasicAttackKind.Firearm)
            return true;
        return attacker != null && attacker.HasAmmoForAttack();
    }

    public static bool SpendAmmoForBasicAttack(SrpBasicAttackKind kind, SrpUnitRuntime attacker)
    {
        if (kind != SrpBasicAttackKind.Firearm)
            return true;
        return attacker != null && attacker.SpendAmmoForAttack();
    }

    public static bool CanDefenderParry(
        SrpBattleState state,
        SrpUnitRuntime attacker,
        SrpUnitRuntime defender,
        SrpSkillData attackSkill = null)
    {
        if (state == null || attacker == null || defender == null)
            return false;
        if (!GetCombatTuning(state).parryEnabled)
            return false;
        if (attacker.eliminated || defender.eliminated || attacker.owner == defender.owner)
            return false;
        if (!defender.HasTag(SrpUnitTags.ParryUser) || defender.reactionPoints <= 0 || defender.IsPgBroken)
            return false;
        if (!IsParryableThreat(attacker, attackSkill))
            return false;
        if (state.ChebyshevAnchor(attacker, defender) > 1)
            return false;
        return IsAttackerInDefenderFrontArc(attacker, defender);
    }

    /// <summary>
    /// 패링할 수 있는 공격인가. 스킬 데이터의 isParryable만 본다.
    /// 공격자의 weaponClass는 표시용이라 판정에 쓰지 않는다.
    /// </summary>
    public static bool IsParryableThreat(SrpUnitRuntime attacker, SrpSkillData attackSkill = null)
    {
        return attacker != null && attackSkill != null && attackSkill.isParryable;
    }

    public static bool IsAttackerInDefenderFrontArc(SrpUnitRuntime attacker, SrpUnitRuntime defender)
    {
        if (attacker == null || defender == null)
            return false;

        return GetFacingDotToSource(attacker, defender) >= DirectionalArcDotThreshold;
    }

    public static AttackOutcome ApplyAttack(SrpUnitRuntime attacker, SrpUnitRuntime defender)
    {
        return ApplyAttack(null, attacker, defender, null);
    }

    public static bool TryApplyOpportunityAttack(
        SrpBattleState state,
        SrpUnitRuntime attacker,
        SrpUnitRuntime defender,
        out AttackOutcome outcome)
    {
        outcome = new AttackOutcome();
        if (state == null || attacker == null || defender == null)
            return false;
        if (attacker.eliminated || defender.eliminated || attacker.owner == defender.owner)
            return false;
        if (attacker.reactionPoints <= 0 || attacker.IsPgBroken)
            return false;

        attacker.reactionPoints = Mathf.Max(0, attacker.reactionPoints - 1);
        attacker.lastReactionKind = SrpReactionKind.ReactionShot;
        attacker.lastReactionRound = state.RoundNumber;
        attacker.lastReactionSourceId = defender.id;
        outcome = ApplyAttack(state, attacker, defender, null, true);
        return true;
    }

    public static AttackOutcome ApplyAttack(SrpBattleState state, SrpUnitRuntime attacker, SrpUnitRuntime defender)
    {
        return ApplyAttack(state, attacker, defender, null);
    }

    public static AttackOutcome ApplySkillReaction(
        SrpBattleState state,
        SrpUnitRuntime attacker,
        SrpUnitRuntime defender,
        SrpSkillData attackSkill,
        ref int hpDamage,
        ref int pgDamage)
    {
        var outcome = new AttackOutcome
        {
            rawDamageToHp = hpDamage,
            rawDamageToPg = pgDamage,
        };
        ApplyDirectionalVulnerability(state, attacker, defender, ref hpDamage, ref pgDamage);
        ApplyStanceGrd(defender, ref pgDamage, ref outcome);
        ApplySustainedDefenseBuffers(state, defender, ref hpDamage, ref pgDamage, ref outcome);
        var skillCoverKind = attacker != null && attacker.weaponClass == SrpWeaponClass.Firearm
            ? SrpBasicAttackKind.Firearm
            : SrpBasicAttackKind.Melee;
        ApplyCoverBuffer(state, attacker, defender, skillCoverKind, ref hpDamage, ref pgDamage, ref outcome);
        ApplyReactionIfAvailable(state, attacker, defender, attackSkill, ref hpDamage, ref pgDamage, ref outcome);
        ApplyCombatTagPressure(attacker, defender, ref hpDamage, ref pgDamage, ref outcome);
        ApplyLowHpPgVulnerability(defender, ref pgDamage, ref outcome);
        RecordDefensivePressure(state, defender);
        return outcome;
    }

    public static AttackOutcome ApplyAttack(SrpBattleState state, SrpUnitRuntime attacker, SrpUnitRuntime defender, SrpSkillData attackSkill)
    {
        return ApplyAttack(state, attacker, defender, attackSkill, false);
    }

    static AttackOutcome ApplyAttack(SrpBattleState state, SrpUnitRuntime attacker, SrpUnitRuntime defender, SrpSkillData attackSkill, bool isOpportunityAttack)
    {
        var attackKind = isOpportunityAttack
            ? SrpBasicAttackKind.Melee
            : ResolveBasicAttackKind(state, attacker, defender);
        var o = new AttackOutcome { basicAttackKind = attackKind };
        int raw = Mathf.Max(1, attacker.attackPower);
        int hpDamage;
        int pgDamage;

        if ((defender.pg <= 0 || defender.groggy) && IsMeleeExecutionThreat(state, attacker, defender))
        {
            o.wasExecution = true;
            hpDamage = Mathf.Max(defender.hp, raw + ExecutionBonusDamage);
            pgDamage = 0;
        }
        else
        {
            GetBaseBasicAttackDamage(attackKind, attacker, out hpDamage, out pgDamage);
            o.rawDamageToHp = hpDamage;
            o.rawDamageToPg = pgDamage;
            ApplyDirectionalVulnerability(state, attacker, defender, ref hpDamage, ref pgDamage);
            ApplyStanceGrd(defender, ref pgDamage, ref o);
            ApplySustainedDefenseBuffers(state, defender, ref hpDamage, ref pgDamage, ref o);
            ApplyCoverBuffer(state, attacker, defender, attackKind, ref hpDamage, ref pgDamage, ref o);
            if (!isOpportunityAttack)
                ApplyReactionIfAvailable(state, attacker, defender, attackSkill, ref hpDamage, ref pgDamage, ref o);
            bool isMajorHpThreat = attackKind == SrpBasicAttackKind.Firearm || isOpportunityAttack;
            ApplyPerfectDefense(attacker, defender, isMajorHpThreat, ref hpDamage, ref o);
            ApplyCombatTagPressure(attacker, defender, ref hpDamage, ref pgDamage, ref o);
            ApplyFirearmHpSpillover(attackKind, hpDamage, ref pgDamage, ref o);
            ApplyLowHpPgVulnerability(defender, ref pgDamage, ref o);
        }

        ApplyResolvedDamage(defender, ref o, hpDamage, pgDamage);
        RecordDefensivePressure(state, defender);
        return o;
    }

    /// <summary>유닛이 사격에 쓰는 총기의 종류. Auto면 주무장이 총기일 때 소총, 아니면 권총(부무장)이다.</summary>
    public static SrpFirearmType ResolveFirearmType(SrpUnitRuntime unit)
    {
        if (unit == null)
            return SrpFirearmType.Rifle;
        if (unit.firearmType != SrpFirearmType.Auto)
            return unit.firearmType;
        return unit.weaponClass == SrpWeaponClass.Firearm ? SrpFirearmType.Rifle : SrpFirearmType.Pistol;
    }

    /// <summary>
    /// 기본 공격의 기준 피해(방향·방어·반응·태그 적용 전). 실제 해결(ApplyAttack)과 적 AI의 가치 비교가 같이 쓴다.
    /// 총기: 소총은 HP 공격력 x 2 + 4, 권총은 HP 공격력 + 4. 근접: HP 공격력/4(최소 1), PG 공격력. 공격 태세면 PG +1.
    /// </summary>
    public static void GetBaseBasicAttackDamage(
        SrpBasicAttackKind attackKind,
        SrpUnitRuntime attacker,
        out int hpDamage,
        out int pgDamage)
    {
        int raw = Mathf.Max(1, attacker != null ? attacker.attackPower : 1);
        switch (attackKind)
        {
            case SrpBasicAttackKind.Firearm:
                hpDamage = ResolveFirearmType(attacker) == SrpFirearmType.Pistol
                    ? raw + PistolHpFlatBonus
                    : raw * 2 + FirearmHpFlatBonus;
                pgDamage = 0;
                break;
            case SrpBasicAttackKind.Melee:
            default:
                hpDamage = Mathf.Max(1, raw / 4);
                pgDamage = raw;
                break;
        }

        if (attacker != null && attacker.stance == SrpStance.Aggressive)
            pgDamage += 1;
    }

    /// <summary>총기 HP 피해가 PG로 번지는 비율(%). 적 AI의 가치 비교에 쓴다.</summary>
    public static int FirearmSpilloverPercent => FirearmHpToPgSpilloverPercent;

    /// <summary>defender가 지금 걸어 둔 엄폐가 attacker의 원거리 사격을 줄여 주는가.</summary>
    public static bool HasCoverAgainst(SrpBattleState state, SrpUnitRuntime attacker, SrpUnitRuntime defender)
    {
        return TryGetCoverMitigation(state, attacker, defender, out _, out _);
    }

    public static void ApplyResolvedDamage(
        SrpUnitRuntime defender,
        ref AttackOutcome outcome,
        int hpDamage,
        int pgDamage)
    {
        if (defender == null)
            return;

        defender.hp -= hpDamage;
        outcome.damageToHp = hpDamage;
        outcome.damageToPg = pgDamage;
        if (!outcome.wasExecution)
        {
            int prevPg = defender.pg;
            if (defender.ApplyPgDamage(pgDamage, out int appliedPg))
                outcome.becameGroggy = true;
            // 재붕괴 보호로 PG가 1에서 멈춘 경우에만 기록한다.
            outcome.pgBreakGuardApplied = defender.pgBreakGuard && prevPg > 0 && appliedPg < Mathf.Min(pgDamage, prevPg);
        }
        else
        {
            defender.pg = 0;
            defender.groggy = false;
        }

        if (defender.hp <= 0)
            outcome.defenderDied = true;
    }

    /// <summary>수비 태세의 상시 감쇠. PG 피해만 줄인다.</summary>
    static void ApplyStanceGrd(SrpUnitRuntime defender, ref int pgDamage, ref AttackOutcome outcome)
    {
        int grd = GetGrd(defender);
        int beforePg = pgDamage;

        pgDamage = Mathf.Max(0, pgDamage - grd);
        outcome.reducedPgByGrd += beforePg - pgDamage;
        outcome.stanceGrdRemaining += grd - (beforePg - pgDamage);
    }

    static bool IsMeleeExecutionThreat(SrpBattleState state, SrpUnitRuntime attacker, SrpUnitRuntime defender)
    {
        if (state == null || attacker == null || defender == null)
            return false;
        return ResolveBasicAttackKind(state, attacker, defender) == SrpBasicAttackKind.Melee;
    }

    static void ApplyLowHpPgVulnerability(SrpUnitRuntime defender, ref int pgDamage, ref AttackOutcome outcome)
    {
        if (defender == null || pgDamage <= 0 || defender.maxHp <= 0)
            return;

        int hpPercent = Mathf.CeilToInt(Mathf.Max(0, defender.hp) * 100f / defender.maxHp);
        int bonusPercent = 0;
        if (hpPercent <= CriticalHpPgVulnerabilityThresholdPercent)
            bonusPercent = CriticalHpPgVulnerabilityBonusPercent;
        else if (hpPercent <= LowHpPgVulnerabilityThresholdPercent)
            bonusPercent = LowHpPgVulnerabilityBonusPercent;

        if (bonusPercent <= 0)
            return;

        int before = pgDamage;
        pgDamage = Mathf.CeilToInt(pgDamage * (100 + bonusPercent) / 100f);
        outcome.bonusPgFromLowHpVulnerability += pgDamage - before;
        outcome.lowHpPgVulnerabilityApplied = outcome.bonusPgFromLowHpVulnerability > 0;
    }

    static void ApplySustainedDefenseBuffers(
        SrpBattleState state,
        SrpUnitRuntime defender,
        ref int hpDamage,
        ref int pgDamage,
        ref AttackOutcome outcome)
    {
        if (state == null || defender == null || defender.stance != SrpStance.Defensive)
            return;

        bool isEngaged = state.CountEngagingEnemies(defender) > 0;
        bool hasPriorDefensiveHit = defender.defensiveHitsRound == state.RoundNumber
            && defender.defensiveHitsTakenThisRound > 0;
        if (isEngaged && hasPriorDefensiveHit)
            ApplySustainedDefenseBuffer(ref pgDamage, ref outcome);

        if (defender.HasTag(SrpUnitTags.Tank) && state.CountEngagingEnemies(defender) >= 2)
            ApplyTankMultiEngagementBuffer(ref hpDamage, ref pgDamage, ref outcome);
    }

    /// <summary>수비 지속 완충. PG 피해만 줄인다.</summary>
    static void ApplySustainedDefenseBuffer(ref int pgDamage, ref AttackOutcome outcome)
    {
        int beforePg = pgDamage;
        pgDamage = Mathf.Max(0, pgDamage - SustainedDefenseGrd);
        outcome.reducedPgBySustainedDefense += beforePg - pgDamage;
        outcome.stanceGrdRemaining += SustainedDefenseGrd - (beforePg - pgDamage);
        outcome.sustainedDefenseBufferApplied = outcome.reducedPgBySustainedDefense > 0;
    }

    static void ApplyTankMultiEngagementBuffer(ref int hpDamage, ref int pgDamage, ref AttackOutcome outcome)
    {
        int beforeHp = hpDamage;
        int beforePg = pgDamage;
        hpDamage = Mathf.Max(0, hpDamage - TankMultiEngagementDef);
        pgDamage = Mathf.Max(0, pgDamage - TankMultiEngagementGrd);
        outcome.reducedHpByTank += beforeHp - hpDamage;
        outcome.reducedPgByTank += beforePg - pgDamage;
        outcome.tankMultiEngagementBufferApplied = outcome.reducedHpByTank > 0 || outcome.reducedPgByTank > 0;
    }

    static void ApplyCoverBuffer(
        SrpBattleState state,
        SrpUnitRuntime attacker,
        SrpUnitRuntime defender,
        SrpBasicAttackKind attackKind,
        ref int hpDamage,
        ref int pgDamage,
        ref AttackOutcome outcome)
    {
        if (!TryGetCoverMitigation(state, attacker, defender, out int coverDef, out int coverGrd))
            return;
        if (attackKind != SrpBasicAttackKind.Firearm)
            return;

        int beforeHp = hpDamage;
        int beforePg = pgDamage;
        outcome.coverGrdCapacity = Mathf.Max(outcome.coverGrdCapacity, coverGrd);
        hpDamage = Mathf.Max(0, hpDamage - coverDef);
        pgDamage = Mathf.Max(0, pgDamage - coverGrd);
        outcome.reducedHpByCover += beforeHp - hpDamage;
        outcome.reducedPgByCover += beforePg - pgDamage;
        outcome.coverBufferApplied = outcome.reducedHpByCover > 0 || outcome.reducedPgByCover > 0;
    }

    static void ApplyPerfectDefense(
        SrpUnitRuntime attacker,
        SrpUnitRuntime defender,
        bool isMajorHpThreat,
        ref int hpDamage,
        ref AttackOutcome outcome)
    {
        if (attacker == null || defender == null || hpDamage <= 0 || isMajorHpThreat)
            return;
        if (!defender.HasTag(SrpUnitTags.Tank))
            return;
        if (defender.stance != SrpStance.Defensive || defender.pg <= 0 || defender.groggy)
            return;
        if (IsAttackerBehindDefender(attacker, defender))
            return;

        outcome.reducedHpByPerfectDefense += hpDamage;
        hpDamage = 0;
        outcome.perfectDefenseApplied = true;
    }

    static void ApplyCombatTagPressure(
        SrpUnitRuntime attacker,
        SrpUnitRuntime defender,
        ref int hpDamage,
        ref int pgDamage,
        ref AttackOutcome outcome)
    {
        if (attacker == null || defender == null || attacker.owner == defender.owner)
            return;
        if (hpDamage <= 0 && pgDamage <= 0)
            return;

        var consumed = defender.ConsumeCombatTags(ConsumableCombatTags);
        if (consumed == SrpCombatTag.None)
            return;

        int hpBonus = 0;
        int pgBonus = 0;
        if ((consumed & SrpCombatTag.Marked) != 0)
            pgBonus += MarkedPgBonus;
        if ((consumed & SrpCombatTag.BalanceBroken) != 0)
            pgBonus += BalanceBrokenPgBonus;
        if ((consumed & SrpCombatTag.KillOrder) != 0)
        {
            hpBonus += KillOrderHpBonus;
            pgBonus += KillOrderPgBonus;
        }

        hpDamage += hpBonus;
        pgDamage += pgBonus;
        outcome.bonusHpFromCombatTags += hpBonus;
        outcome.bonusPgFromCombatTags += pgBonus;
        outcome.consumedCombatTags |= consumed;
        outcome.combatTagBonusApplied = hpBonus > 0 || pgBonus > 0;
    }

    static bool TryGetCoverMitigation(
        SrpBattleState state,
        SrpUnitRuntime attacker,
        SrpUnitRuntime defender,
        out int coverDef,
        out int coverGrd)
    {
        coverDef = 0;
        coverGrd = 0;
        if (state == null || attacker == null || defender == null || !defender.coverActive)
            return false;
        if (state.ChebyshevAnchor(attacker, defender) <= 1)
            return false;

        if (state.HasCoverBetween(attacker, defender, out var segment)
            && state.HasAdjacentCoverSource(defender, segment.x, segment.y))
        {
            coverDef = segment.coverDef > 0 ? segment.coverDef : CoverDef;
            coverGrd = segment.coverGrd > 0 ? segment.coverGrd : CoverGrd;
            return true;
        }

        if (state.TryGetCoverObjectAt(defender.coverSourceX, defender.coverSourceY, out var coverObject)
            && state.HasAdjacentCoverSource(defender, defender.coverSourceX, defender.coverSourceY))
        {
            coverDef = coverObject.coverDef > 0 ? coverObject.coverDef : CoverDef;
            coverGrd = coverObject.coverGrd > 0 ? coverObject.coverGrd : CoverGrd;
            return true;
        }

        return false;
    }

    static void RecordDefensivePressure(SrpBattleState state, SrpUnitRuntime defender)
    {
        if (state == null || defender == null || defender.stance != SrpStance.Defensive)
            return;
        if (defender.defensiveHitsRound != state.RoundNumber)
        {
            defender.defensiveHitsRound = state.RoundNumber;
            defender.defensiveHitsTakenThisRound = 0;
        }
        defender.defensiveHitsTakenThisRound++;
    }

    static void ApplyFirearmHpSpillover(SrpBasicAttackKind attackKind, int hpDamage, ref int pgDamage, ref AttackOutcome outcome)
    {
        if (attackKind != SrpBasicAttackKind.Firearm || hpDamage <= 0)
            return;

        int spillover = Mathf.FloorToInt(hpDamage * FirearmHpToPgSpilloverPercent / 100f);
        outcome.firearmPgSpillover += spillover;
        int remainingCoverGrd = Mathf.Max(0, outcome.coverGrdCapacity - outcome.reducedPgByCover);
        if (remainingCoverGrd > 0)
        {
            int reducedByCover = Mathf.Min(spillover, remainingCoverGrd);
            spillover -= reducedByCover;
            outcome.reducedPgByCover += reducedByCover;
            outcome.coverBufferApplied = true;
        }
        // 총기는 직접 PG 피해가 거의 없어 상시 PG 감쇠가 남는다. 남은 몫으로 파급 PG를 줄인다.
        if (outcome.stanceGrdRemaining > 0 && spillover > 0)
        {
            int reducedByStance = Mathf.Min(spillover, outcome.stanceGrdRemaining);
            spillover -= reducedByStance;
            outcome.stanceGrdRemaining -= reducedByStance;
            outcome.reducedPgByGrd += reducedByStance;
        }
        pgDamage += spillover;
    }

    static void ApplyReactionIfAvailable(
        SrpBattleState state,
        SrpUnitRuntime attacker,
        SrpUnitRuntime defender,
        SrpSkillData attackSkill,
        ref int hpDamage,
        ref int pgDamage,
        ref AttackOutcome outcome)
    {
        if (state == null || defender.reactionPoints <= 0 || defender.IsPgBroken)
            return;

        SrpReactionKind reaction = ChooseReaction(state, attacker, defender, attackSkill);
        if (reaction == SrpReactionKind.None)
            return;

        defender.reactionPoints = Mathf.Max(0, defender.reactionPoints - 1);
        defender.lastReactionKind = reaction;
        defender.lastReactionRound = state.RoundNumber;
        defender.lastReactionSourceId = attacker != null ? attacker.id : -1;
        outcome.reactionKind = reaction;
        outcome.reactionSpentRp = true;

        if (reaction == SrpReactionKind.Guard)
        {
            int beforeHp = hpDamage;
            int beforePg = pgDamage;
            hpDamage = Mathf.Max(0, hpDamage - GuardReactionDef);
            pgDamage = Mathf.Max(0, pgDamage - GuardReactionGrd);
            outcome.reducedHpByDef += beforeHp - hpDamage;
            outcome.reducedPgByGrd += beforePg - pgDamage;
        }
        else if (reaction == SrpReactionKind.Dodge)
        {
            if (DoesDodgeSucceed(state, attacker, defender))
            {
                outcome.wasDodged = true;
                hpDamage = 0;
                pgDamage = 0;
            }
            else
            {
                outcome.dodgeFailed = true;
            }
        }
        else if (reaction == SrpReactionKind.Parry)
        {
            outcome.wasParried = true;
            hpDamage = 0;
            pgDamage = 0;
            ApplyParryReward(state, attacker, ref outcome);
        }
    }

    static void ApplyParryReward(SrpBattleState state, SrpUnitRuntime attacker, ref AttackOutcome outcome)
    {
        if (attacker == null || attacker.eliminated)
            return;

        if (attacker.ApplyPgDamage(ParryCounterPgDamage, out int appliedPg))
            outcome.parryCounterBecameGroggy = true;
        outcome.parryCounterDamageToPg = appliedPg;

        attacker.AddCombatTag(
            SrpCombatTag.BalanceBroken,
            state != null ? state.RoundNumber + ParryBalanceBrokenDurationRounds : 0);
        outcome.parryAppliedBalanceBreak = true;
    }

    static SrpReactionKind ChooseReaction(SrpBattleState state, SrpUnitRuntime attacker, SrpUnitRuntime defender, SrpSkillData attackSkill)
    {
        if (defender == null)
            return SrpReactionKind.None;

        if (CanDefenderParry(state, attacker, defender, attackSkill))
            return SrpReactionKind.Parry;
        if (CanDefenderDodge(state, attacker, defender))
            return SrpReactionKind.Dodge;
        if (defender.stance == SrpStance.Defensive)
            return SrpReactionKind.Guard;
        return SrpReactionKind.None;
    }

    public static bool CanDefenderDodge(SrpBattleState state, SrpUnitRuntime attacker, SrpUnitRuntime defender)
    {
        if (state == null || attacker == null || defender == null)
            return false;
        if (!GetCombatTuning(state).dodgeEnabled)
            return false;
        if (attacker.eliminated || defender.eliminated || attacker.owner == defender.owner)
            return false;
        if (defender.stance != SrpStance.Aggressive || defender.reactionPoints <= 0 || defender.IsPgBroken)
            return false;
        if (ResolveBasicAttackKind(state, attacker, defender) == SrpBasicAttackKind.Melee)
            return false;
        return state.ChebyshevAnchor(attacker, defender) > 1;
    }

    /// <summary>회피의 기준 성공률(%) 기본값. 정면에서, 속도가 같은 상대에게 받는 공격의 성공률이다. 전투마다의 값은 SrpCombatTuning에 있다.</summary>
    public static int DodgeChancePercent => DodgeSuccessChancePercent;

    static readonly SrpCombatTuning DefaultCombatTuning = SrpCombatTuning.CreateDefault();

    /// <summary>전투 상태의 전투 반응 규칙. 상태나 값이 없으면 기본값(기존 동작)이다.</summary>
    public static SrpCombatTuning GetCombatTuning(SrpBattleState state)
    {
        return state != null && state.CombatTuning != null ? state.CombatTuning : DefaultCombatTuning;
    }

    /// <summary>
    /// attacker의 공격을 defender가 회피할 확률(%). 실제 판정과 HUD 예상 표시가 같이 쓴다.
    /// 기준 성공률(SrpCombatTuning, 기본 50)에서 측면 공격은 -15, 후면 공격은 -30을 하고, 속도 차이(방어자 - 공격자) 1마다 2를 더한 뒤
    /// 10~80 안으로 자른다. 회피를 시도할 수 있는지는 CanDefenderDodge가 따로 본다.
    /// </summary>
    public static int GetDodgeChancePercent(SrpBattleState state, SrpUnitRuntime attacker, SrpUnitRuntime defender)
    {
        int chance = GetCombatTuning(state).DodgeBaseChancePercent;
        if (attacker == null || defender == null)
            return chance;

        if (!IsAttackerInDefenderFrontArc(attacker, defender))
            chance -= IsAttackerBehindDefender(attacker, defender) ? DodgeRearPenaltyPercent : DodgeSidePenaltyPercent;
        chance += (defender.speed - attacker.speed) * DodgeSpeedWeightPercent;
        return Mathf.Clamp(chance, DodgeMinChancePercent, DodgeMaxChancePercent);
    }

    static bool DoesDodgeSucceed(SrpBattleState state, SrpUnitRuntime attacker, SrpUnitRuntime defender)
    {
        if (state == null || attacker == null || defender == null)
            return false;
        // 예상 계산에서는 난수를 굴리지 않고 회피 실패(피해 그대로)로 가정한다.
        if (state.IsPreview)
            return false;

        return state.NextRandomPercent() < GetDodgeChancePercent(state, attacker, defender);
    }

    static void ApplyDirectionalVulnerability(
        SrpBattleState state,
        SrpUnitRuntime attacker,
        SrpUnitRuntime defender,
        ref int hpDamage,
        ref int pgDamage)
    {
        if (attacker == null || defender == null)
            return;
        if (!GetCombatTuning(state).directionalBonusEnabled)
            return;
        if (attacker.anchorX == defender.anchorX && attacker.anchorY == defender.anchorY)
            return;
        if (IsAttackerInDefenderFrontArc(attacker, defender))
            return;

        bool isBackAttack = IsAttackerBehindDefender(attacker, defender);
        hpDamage += isBackAttack ? BackAttackHpBonus : SideAttackHpBonus;
        pgDamage += isBackAttack ? BackAttackPgBonus : SideAttackPgBonus;
    }

    public static bool IsAttackerBehindDefender(SrpUnitRuntime attacker, SrpUnitRuntime defender)
    {
        return GetFacingDotToSource(attacker, defender) <= -DirectionalArcDotThreshold;
    }

    static float GetFacingDotToSource(SrpUnitRuntime source, SrpUnitRuntime defender)
    {
        if (source == null || defender == null)
            return 0f;

        var toSource = new Vector2(source.anchorX - defender.anchorX, source.anchorY - defender.anchorY);
        if (toSource.sqrMagnitude <= Mathf.Epsilon)
            return 0f;

        return Vector2.Dot(FacingToVector(defender.facing), toSource.normalized);
    }

    static Vector2 FacingToVector(SrpFacing facing)
    {
        switch (facing)
        {
            case SrpFacing.North:
                return Vector2.up;
            case SrpFacing.East:
                return Vector2.right;
            case SrpFacing.South:
                return Vector2.down;
            case SrpFacing.West:
                return Vector2.left;
            default:
                return Vector2.zero;
        }
    }

    static int GetGrd(SrpUnitRuntime defender)
    {
        return defender != null && defender.stance == SrpStance.Defensive ? DefensiveStanceGrd : 0;
    }
}
