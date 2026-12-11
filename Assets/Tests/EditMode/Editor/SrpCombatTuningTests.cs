using NUnit.Framework;

/// <summary>
/// 전투 반응 규칙(SrpCombatTuning) 테스트: 실험 설정 파일의 combat 묶음, 패링·회피·측후면 보너스 끄기, 회피 기준 성공률.
/// 기본값은 기존 동작과 같아야 한다(다른 테스트와 시뮬레이션 임계치가 그대로 통과하는 것으로도 확인한다).
/// </summary>
[Category("SrpM1All")]
public class SrpCombatTuningTests
{
    [TestCase(TestName = "전투 반응 규칙: 기본값은 패링·회피·측후면 보너스 켬, 회피 50%")]
    public void Defaults_MatchPreviousBehavior()
    {
        var c = SrpCombatTuning.CreateDefault();
        Assert.That(c.parryEnabled, Is.True);
        Assert.That(c.dodgeEnabled, Is.True);
        Assert.That(c.directionalBonusEnabled, Is.True);
        Assert.That(c.dodgeBaseChancePercent, Is.EqualTo(SrpCombatResolver.DodgeChancePercent));
        Assert.That(c.IsDefault, Is.True);
        Assert.That(SrpExperimentSettings.CreateDefault().DescribeRules(),
            Is.EqualTo("적 AI 켬 · 되감기 무제한 · 이동 짧게/길게 1회 ×2 · 안개 끔"));
    }

    [TestCase(TestName = "전투 반응 규칙: 설정 파일 combat 묶음을 읽고 범위 밖 값은 경계로 맞춘다")]
    public void Settings_ReadsCombatSection()
    {
        string json = "{ \"combat\": { \"parryEnabled\": false, \"dodgeEnabled\": true, \"dodgeBaseChancePercent\": 150, \"directionalBonusEnabled\": false } }";
        var result = SrpExperimentSettingsReader.Parse(json);
        Assert.That(result.HasError, Is.False, result.error);
        Assert.That(result.warnings.Count, Is.EqualTo(1), string.Join(" / ", result.warnings));
        Assert.That(result.warnings[0], Does.Contain("combat.dodgeBaseChancePercent"));
        var c = result.settings.combatTuning;
        Assert.That(c.parryEnabled, Is.False);
        Assert.That(c.dodgeEnabled, Is.True);
        Assert.That(c.dodgeBaseChancePercent, Is.EqualTo(100));
        Assert.That(c.directionalBonusEnabled, Is.False);
        Assert.That(result.settings.DescribeRules(), Does.EndWith(" · 패링 끔, 회피 100%, 측후면 보너스 끔"));
    }

    [TestCase(TestName = "전투 반응 규칙: 기본값이 아닌 값도 템플릿으로 쓰고 읽으면 같고, 지금 설정에 넣고 읽을 수 있다")]
    public void Settings_RoundTripAndApply()
    {
        var custom = SrpExperimentSettings.CreateDefault();
        custom.combatTuning.dodgeEnabled = false;
        custom.combatTuning.dodgeBaseChancePercent = 35;
        string template = SrpExperimentSettingsReader.BuildTemplate(custom);
        Assert.That(template, Does.Contain("\"combat\": {"));
        var result = SrpExperimentSettingsReader.Parse(template);
        Assert.That(result.warnings, Is.Empty);
        Assert.That(result.settings.SameAs(custom), Is.True);
        Assert.That(result.settings.SameAs(SrpExperimentSettings.CreateDefault()), Is.False);

        var saved = SrpGameSettings.CaptureExperimentSettings();
        try
        {
            SrpGameSettings.ApplyExperimentSettings(custom);
            Assert.That(SrpGameSettings.CombatTuning.dodgeEnabled, Is.False);
            Assert.That(SrpGameSettings.CaptureExperimentSettings().SameAs(custom), Is.True);
        }
        finally
        {
            SrpGameSettings.ApplyExperimentSettings(saved);
        }
    }

    [TestCase(TestName = "전투 반응 규칙: 전투 상태 복제(되감기 스냅숏)는 값을 따로 들고 간다")]
    public void State_CloneCopiesTuning()
    {
        var state = CreateState(5, 5);
        state.CombatTuning.parryEnabled = false;
        var copy = state.Clone();
        Assert.That(copy.CombatTuning.parryEnabled, Is.False);
        copy.CombatTuning.parryEnabled = true;
        Assert.That(state.CombatTuning.parryEnabled, Is.False);
    }

    [TestCase(TestName = "전투 반응 규칙: 회피를 끄면 회피 시도가 없고, 기준 성공률을 바꾸면 회피 확률이 바뀐다")]
    public void Dodge_ToggleAndBaseChance()
    {
        var state = CreateState(9, 9);
        var defender = AddUnit(state, 1, 1, 4, 4);
        defender.stance = SrpStance.Aggressive;
        defender.facing = SrpFacing.East;
        defender.reactionPoints = 1;
        var shooter = AddUnit(state, 2, 0, 7, 4);
        shooter.weaponClass = SrpWeaponClass.Firearm;
        shooter.attackRange = 4;
        shooter.maxAmmo = shooter.ammo = 1;

        Assert.That(SrpCombatResolver.CanDefenderDodge(state, shooter, defender), Is.True);
        Assert.That(SrpCombatResolver.GetDodgeChancePercent(state, shooter, defender), Is.EqualTo(50));

        state.CombatTuning.dodgeBaseChancePercent = 30;
        Assert.That(SrpCombatResolver.GetDodgeChancePercent(state, shooter, defender), Is.EqualTo(30));

        state.CombatTuning.dodgeEnabled = false;
        Assert.That(SrpCombatResolver.CanDefenderDodge(state, shooter, defender), Is.False);
    }

    [TestCase(TestName = "전투 반응 규칙: 패링을 끄면 정면 패링 가능 공격도 패링할 수 없다")]
    public void Parry_Toggle()
    {
        var state = CreateState(5, 5);
        var defender = AddUnit(state, 1, 0, 2, 2);
        defender.facing = SrpFacing.North;
        defender.tags = (int)SrpUnitTags.ParryUser;
        defender.reactionPoints = 1;
        var attacker = AddUnit(state, 2, 1, 2, 3);
        var skill = new SrpSkillData { id = "parry_test", isParryable = true };

        Assert.That(SrpCombatResolver.CanDefenderParry(state, attacker, defender, skill), Is.True);
        state.CombatTuning.parryEnabled = false;
        Assert.That(SrpCombatResolver.CanDefenderParry(state, attacker, defender, skill), Is.False);
    }

    [TestCase(TestName = "전투 반응 규칙: 측후면 보너스를 끄면 후면 공격도 정면과 같은 피해를 준다")]
    public void Directional_Toggle()
    {
        var state = CreateState(5, 5);
        var defender = AddUnit(state, 1, 1, 2, 2);
        defender.facing = SrpFacing.North;
        var attacker = AddUnit(state, 2, 0, 2, 1);
        attacker.attackPower = 10;

        var on = state.Clone();
        var onOutcome = SrpCombatResolver.ApplyAttack(on, on.Units[1], on.Units[0]);
        var off = state.Clone();
        off.CombatTuning.directionalBonusEnabled = false;
        var offOutcome = SrpCombatResolver.ApplyAttack(off, off.Units[1], off.Units[0]);

        Assert.That(SrpCombatResolver.IsAttackerBehindDefender(attacker, defender), Is.True);
        Assert.That(onOutcome.damageToHp + onOutcome.damageToPg, Is.GreaterThan(offOutcome.damageToHp + offOutcome.damageToPg));
    }

    static SrpUnitRuntime AddUnit(SrpBattleState state, int id, int owner, int x, int y)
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
            attackPower = 0,
            attackRange = 1,
            weaponClass = SrpWeaponClass.Melee,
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

    static SrpBattleState CreateState(int width, int height)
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
        });
    }
}
