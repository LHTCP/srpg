using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;

/// <summary>
/// 13차 테스트: 실험 설정 파일(srpg-settings.json)과 AI 판단 기준 규칙 객체(SrpAiTuning).
/// 정규화(범위 경계, 모르는 키, 형식 오류, 파싱 실패 시 기본값), 템플릿 왕복과 기본값 회귀, 파일 위치(대체 위치),
/// 지금 설정에 넣고 읽기, AI 기준의 스냅숏 복제와 판단 반영, 시뮬레이션 기본값 동일.
/// 시뮬레이션 임계치 테스트는 설정 파일을 읽지 않고 코드 기본값으로 돈다.
/// </summary>
[Category("SrpM1All")]
public class SrpM1Phase13Tests
{
    // ── 기본값 회귀 ──────────────────────────────────────────────────────────

    [TestCase(TestName = "실험 설정: 기본값이 12차까지의 코드 기본값과 같다")]
    public void Settings_DefaultsMatchPreviousCode()
    {
        var s = SrpExperimentSettings.CreateDefault();
        Assert.That(s.enemyAiEnabled, Is.True);
        Assert.That(s.rewindLimit, Is.EqualTo(SrpRewindBudget.Unlimited));
        Assert.That(s.rewindPerSideInHotseat, Is.False);
        Assert.That(s.moveRule.mode, Is.EqualTo(SrpMoveMode.ShortLong));
        Assert.That(s.moveRule.movesPerActivation, Is.EqualTo(1));
        Assert.That(s.moveRule.longRangeMultiplier, Is.EqualTo(2f));
        Assert.That(s.moveRule.endActivationAfterLongMove, Is.True);
        Assert.That(s.fogEnabled, Is.False);
        Assert.That(s.fogSightRange, Is.EqualTo(7));
        Assert.That(s.fogInHotseat, Is.False);
        // 11차 SrpEnemyAi 상수(AvoidDangerForShooters, AvoidDangerHpPercent, DangerousTilePenalty)의 값.
        Assert.That(s.aiTuning.avoidDangerForShooters, Is.True);
        Assert.That(s.aiTuning.avoidDangerHpPercent, Is.EqualTo(50));
        Assert.That(s.aiTuning.dangerousTilePenalty, Is.EqualTo(150));
        Assert.That(new SrpBattleState().AiTuning.IsDefault, Is.True, "전투 상태의 기본 AI 기준이 기본값이 아닙니다.");
    }

    [TestCase(TestName = "실험 설정: 기본값 템플릿을 그대로 읽으면 경고 없이 기본값이 나온다")]
    public void Settings_TemplateRoundTripsToDefaults()
    {
        string template = SrpExperimentSettingsReader.BuildTemplate(SrpExperimentSettings.CreateDefault());
        var result = SrpExperimentSettingsReader.Parse(template);
        Assert.That(result.HasError, Is.False, result.error);
        Assert.That(result.warnings, Is.Empty);
        Assert.That(result.settings.SameAs(SrpExperimentSettings.CreateDefault()), Is.True);
        foreach (string path in SrpExperimentSettingsReader.AllKeyPaths())
        {
            string key = path.Substring(path.LastIndexOf('.') + 1);
            Assert.That(template, Does.Contain($"\"{key}\":"), $"템플릿에 {path}가 없습니다.");
        }
        Assert.That(template, Does.Contain("\"_sightRange\":"), "값 옆 설명 키가 없습니다.");
    }

    [TestCase(TestName = "실험 설정: 기본값이 아닌 값도 템플릿으로 쓰고 읽으면 같다")]
    public void Settings_CustomValuesRoundTrip()
    {
        var custom = SrpExperimentSettings.CreateDefault();
        custom.enemyAiEnabled = false;
        custom.rewindLimit = 4;
        custom.rewindPerSideInHotseat = true;
        custom.moveRule = new SrpMoveRule { mode = SrpMoveMode.Legacy, movesPerActivation = 2, longRangeMultiplier = 1.5f, endActivationAfterLongMove = false };
        custom.fogEnabled = true;
        custom.fogSightRange = 5;
        custom.fogInHotseat = true;
        custom.aiTuning = new SrpAiTuning { avoidDangerForShooters = false, avoidDangerHpPercent = 30, dangerousTilePenalty = 90 };

        var result = SrpExperimentSettingsReader.Parse(SrpExperimentSettingsReader.BuildTemplate(custom));
        Assert.That(result.warnings, Is.Empty);
        Assert.That(result.settings.SameAs(custom), Is.True);
    }

    [TestCase(TestName = "실험 설정: 빈 객체와 일부 키만 있는 파일은 빠진 값을 기본값으로 채운다")]
    public void Settings_MissingKeysUseDefaults()
    {
        var empty = SrpExperimentSettingsReader.Parse("{}");
        Assert.That(empty.HasError, Is.False);
        Assert.That(empty.warnings, Is.Empty);
        Assert.That(empty.settings.SameAs(SrpExperimentSettings.CreateDefault()), Is.True);

        var partial = SrpExperimentSettingsReader.Parse("{ \"fog\": { \"enabled\": true }, \"move\": { \"mode\": \"legacy\" } }");
        Assert.That(partial.warnings, Is.Empty);
        Assert.That(partial.settings.fogEnabled, Is.True);
        Assert.That(partial.settings.fogSightRange, Is.EqualTo(SrpFogRule.DefaultSightRange));
        Assert.That(partial.settings.moveRule.mode, Is.EqualTo(SrpMoveMode.Legacy), "방식 이름은 대소문자를 가리지 않는다");
        Assert.That(partial.settings.enemyAiEnabled, Is.True);
    }

    // ── 범위 경계 ────────────────────────────────────────────────────────────

    [TestCase("{\"fog\":{\"sightRange\":0}}", "fog.sightRange", 1)]
    [TestCase("{\"fog\":{\"sightRange\":21}}", "fog.sightRange", 20)]
    [TestCase("{\"rewind\":{\"limit\":-5}}", "rewind.limit", -1)]
    [TestCase("{\"rewind\":{\"limit\":100}}", "rewind.limit", 99)]
    [TestCase("{\"move\":{\"movesPerActivation\":0}}", "move.movesPerActivation", 1)]
    [TestCase("{\"move\":{\"movesPerActivation\":3}}", "move.movesPerActivation", 2)]
    [TestCase("{\"ai\":{\"avoidDangerHpPercent\":-1}}", "ai.avoidDangerHpPercent", 0)]
    [TestCase("{\"ai\":{\"avoidDangerHpPercent\":101}}", "ai.avoidDangerHpPercent", 100)]
    [TestCase("{\"ai\":{\"dangerousTilePenalty\":-10}}", "ai.dangerousTilePenalty", 0)]
    [TestCase("{\"ai\":{\"dangerousTilePenalty\":5000}}", "ai.dangerousTilePenalty", 1000)]
    public void Settings_OutOfRangeIsClampedWithWarning(string json, string path, int expected)
    {
        var result = SrpExperimentSettingsReader.Parse(json);
        Assert.That(result.HasError, Is.False);
        Assert.That(result.warnings.Count, Is.EqualTo(1));
        Assert.That(result.warnings[0], Does.StartWith(path + ":"));
        Assert.That(ReadInt(result.settings, path), Is.EqualTo(expected));
    }

    [TestCase(TestName = "실험 설정: 범위 양 끝 값은 경고 없이 그대로 쓴다")]
    public void Settings_BoundaryValuesAreKept()
    {
        var low = SrpExperimentSettingsReader.Parse(
            "{\"rewind\":{\"limit\":-1},\"move\":{\"movesPerActivation\":1,\"longRangeMultiplier\":1},"
            + "\"fog\":{\"sightRange\":1},\"ai\":{\"avoidDangerHpPercent\":0,\"dangerousTilePenalty\":0}}");
        Assert.That(low.warnings, Is.Empty);
        Assert.That(low.settings.rewindLimit, Is.EqualTo(-1));
        Assert.That(low.settings.moveRule.longRangeMultiplier, Is.EqualTo(1f));
        Assert.That(low.settings.fogSightRange, Is.EqualTo(1));
        Assert.That(low.settings.aiTuning.dangerousTilePenalty, Is.EqualTo(0));

        var high = SrpExperimentSettingsReader.Parse(
            "{\"rewind\":{\"limit\":99},\"move\":{\"movesPerActivation\":2,\"longRangeMultiplier\":4.0},"
            + "\"fog\":{\"sightRange\":20},\"ai\":{\"avoidDangerHpPercent\":100,\"dangerousTilePenalty\":1000}}");
        Assert.That(high.warnings, Is.Empty);
        Assert.That(high.settings.rewindLimit, Is.EqualTo(99));
        Assert.That(high.settings.moveRule.movesPerActivation, Is.EqualTo(2));
        Assert.That(high.settings.moveRule.longRangeMultiplier, Is.EqualTo(4f));
        Assert.That(high.settings.aiTuning.avoidDangerHpPercent, Is.EqualTo(100));

        var zero = SrpExperimentSettingsReader.Parse("{\"rewind\":{\"limit\":0}}");
        Assert.That(zero.warnings, Is.Empty);
        Assert.That(zero.settings.rewindLimit, Is.EqualTo(0), "0은 되감기 끔이다");
    }

    [TestCase(TestName = "실험 설정: 긴 이동 배수가 범위 밖이면 경계로 맞추고 경고한다")]
    public void Settings_LongRangeMultiplierIsClamped()
    {
        var low = SrpExperimentSettingsReader.Parse("{\"move\":{\"longRangeMultiplier\":0.5}}");
        Assert.That(low.warnings.Count, Is.EqualTo(1));
        Assert.That(low.settings.moveRule.longRangeMultiplier, Is.EqualTo(SrpMoveRule.MinLongRangeMultiplier));
        var high = SrpExperimentSettingsReader.Parse("{\"move\":{\"longRangeMultiplier\":9}}");
        Assert.That(high.warnings.Count, Is.EqualTo(1));
        Assert.That(high.settings.moveRule.longRangeMultiplier, Is.EqualTo(SrpMoveRule.MaxLongRangeMultiplier));
    }

    // ── 모르는 키, 형식 오류 ─────────────────────────────────────────────────

    [TestCase(TestName = "실험 설정: 모르는 키는 무시하고 경고하며 나머지 값은 읽는다")]
    public void Settings_UnknownKeysAreIgnoredWithWarning()
    {
        var result = SrpExperimentSettingsReader.Parse(
            "{ \"fogg\": 1, \"fog\": { \"enabled\": true, \"SightRange\": 3, \"_메모\": \"설명\" }, \"_help\": [1, 2], \"sightRange\": 5 }");
        Assert.That(result.HasError, Is.False);
        Assert.That(result.warnings.Count, Is.EqualTo(3), string.Join(" / ", result.warnings));
        Assert.That(result.warnings[0], Does.StartWith("fogg:"));
        Assert.That(result.warnings[1], Does.StartWith("fog.SightRange:").And.Contains("sightRange"), "대소문자 안내");
        Assert.That(result.warnings[2], Does.StartWith("sightRange:").And.Contains("fog.sightRange"), "묶음 안내");
        Assert.That(result.settings.fogEnabled, Is.True, "아는 키는 읽는다");
        Assert.That(result.settings.fogSightRange, Is.EqualTo(SrpFogRule.DefaultSightRange));
    }

    [TestCase(TestName = "실험 설정: 형식이 틀린 값은 그 키만 기본값으로 두고 경고한다")]
    public void Settings_WrongTypeUsesDefaultForThatKey()
    {
        var result = SrpExperimentSettingsReader.Parse(
            "{ \"enemyAiEnabled\": \"false\", \"fog\": { \"enabled\": true, \"sightRange\": 6.5 }, \"rewind\": 3, "
            + "\"move\": { \"mode\": \"Fast\", \"movesPerActivation\": null }, \"ai\": { \"avoidDangerForShooters\": 0 } }");
        Assert.That(result.HasError, Is.False);
        Assert.That(result.warnings.Count, Is.EqualTo(6), string.Join(" / ", result.warnings));
        Assert.That(result.settings.enemyAiEnabled, Is.True);
        Assert.That(result.settings.fogEnabled, Is.True);
        Assert.That(result.settings.fogSightRange, Is.EqualTo(SrpFogRule.DefaultSightRange));
        Assert.That(result.settings.rewindLimit, Is.EqualTo(SrpRewindBudget.Unlimited));
        Assert.That(result.settings.moveRule.mode, Is.EqualTo(SrpMoveMode.ShortLong));
        Assert.That(result.settings.moveRule.movesPerActivation, Is.EqualTo(1));
        Assert.That(result.settings.aiTuning.avoidDangerForShooters, Is.True);
    }

    [TestCase(TestName = "실험 설정: 같은 키가 두 번 있으면 뒤의 값을 쓰고 경고한다, 모르는 버전도 경고한다")]
    public void Settings_DuplicateKeyAndVersion()
    {
        var result = SrpExperimentSettingsReader.Parse("{ \"version\": 2, \"fog\": { \"sightRange\": 4, \"sightRange\": 9 } }");
        Assert.That(result.warnings.Count, Is.EqualTo(2), string.Join(" / ", result.warnings));
        Assert.That(result.settings.fogSightRange, Is.EqualTo(9));
    }

    // ── 파싱 실패 ────────────────────────────────────────────────────────────

    [TestCase("", TestName = "실험 설정 파싱 실패: 빈 파일")]
    [TestCase("{ \"fog\": { \"enabled\": true, } }", TestName = "실험 설정 파싱 실패: 끝 쉼표")]
    [TestCase("{ \"fog\": { \"sightRange\": 3 }\n// 메모\n}", TestName = "실험 설정 파싱 실패: 주석")]
    [TestCase("{ 'fog': 1 }", TestName = "실험 설정 파싱 실패: 작은따옴표")]
    [TestCase("{ \"fog\": { \"enabled\": true }", TestName = "실험 설정 파싱 실패: 닫는 괄호 없음")]
    [TestCase("[1, 2]", TestName = "실험 설정 파싱 실패: 맨 바깥이 배열")]
    [TestCase("{ \"a\": 1 } x", TestName = "실험 설정 파싱 실패: 뒤에 남은 글자")]
    [TestCase("{ \"path\": \"C:\\Users\" }", TestName = "실험 설정 파싱 실패: 잘못된 이스케이프")]
    public void Settings_ParseFailureUsesAllDefaults(string json)
    {
        // 앞부분의 값(fog.enabled: true)이 읽혔더라도 파싱이 실패하면 하나도 쓰지 않는다.
        var result = SrpExperimentSettingsReader.Parse(json);
        Assert.That(result.HasError, Is.True);
        Assert.That(result.error, Does.Contain("기본값"));
        Assert.That(result.settings.SameAs(SrpExperimentSettings.CreateDefault()), Is.True);
    }

    [TestCase(TestName = "실험 설정: 파싱 오류는 몇 번째 줄인지 알려 준다")]
    public void Settings_ParseErrorReportsLine()
    {
        var result = SrpExperimentSettingsReader.Parse("{\n  \"fog\": {\n    \"enabled\": tru\n  }\n}");
        Assert.That(result.error, Does.Contain("3행"));
    }

    [TestCase(TestName = "작은 JSON 읽기: 문자열 이스케이프, 음수·지수, 중첩 배열, BOM")]
    public void MiniJson_ParsesValues()
    {
        Assert.That(SrpMiniJson.TryParse("\uFEFF{\"a\":\"x\\\"y\\u0041\\n\",\"b\":-1.5e2,\"c\":[true,null,[]],\"d\":{}}", out object root, out string error), Is.True, error);
        var obj = (SrpMiniJson.JsonObject)root;
        Assert.That(obj.members.Count, Is.EqualTo(4));
        Assert.That(obj.members[0].Value, Is.EqualTo("x\"yA\n"));
        Assert.That(obj.members[1].Value, Is.EqualTo(-150.0));
        var list = (List<object>)obj.members[2].Value;
        Assert.That(list[0], Is.EqualTo(true));
        Assert.That(list[1], Is.Null);
        Assert.That(list[2], Is.InstanceOf<List<object>>());
        Assert.That(obj.members[3].Value, Is.InstanceOf<SrpMiniJson.JsonObject>());
        Assert.That(SrpMiniJson.TryParse("01", out _, out _), Is.False, "앞자리 0 뒤에 숫자가 이어지면 값 뒤 남은 글자로 본다");
    }

    // ── 파일 위치 ────────────────────────────────────────────────────────────

    [TestCase(TestName = "설정 파일: 없으면 기본 위치에 템플릿을 쓰고, 다음에는 그 파일을 읽는다")]
    public void SettingsFile_CreatesTemplateThenReadsIt()
    {
        string root = NewTempDir();
        try
        {
            string primary = Path.Combine(root, "exe");
            string fallback = Path.Combine(root, "persistent");
            Directory.CreateDirectory(primary);

            var first = SrpExperimentSettingsFile.Load(primary, fallback);
            Assert.That(first.templateCreated, Is.True);
            Assert.That(first.usedFallbackLocation, Is.False);
            Assert.That(first.path, Is.EqualTo(Path.Combine(primary, SrpExperimentSettingsFile.FileName)));
            Assert.That(File.Exists(first.path), Is.True);
            Assert.That(first.settings.SameAs(SrpExperimentSettings.CreateDefault()), Is.True);

            File.WriteAllText(first.path, File.ReadAllText(first.path).Replace("\"sightRange\": 7", "\"sightRange\": 5"));
            var second = SrpExperimentSettingsFile.Load(primary, fallback);
            Assert.That(second.templateCreated, Is.False);
            Assert.That(second.HasError, Is.False, second.error);
            Assert.That(second.warnings, Is.Empty);
            Assert.That(second.settings.fogSightRange, Is.EqualTo(5));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [TestCase(TestName = "설정 파일: 기본 위치에 쓸 수 없으면 대체 위치에 쓰고 읽는다")]
    public void SettingsFile_FallsBackWhenPrimaryIsNotWritable()
    {
        string root = NewTempDir();
        try
        {
            // 기본 위치 폴더 자리에 파일이 있어 폴더를 만들 수도, 그 안에 쓸 수도 없다.
            string primary = Path.Combine(root, "blocked");
            File.WriteAllText(primary, "not a directory");
            string fallback = Path.Combine(root, "persistent");

            var first = SrpExperimentSettingsFile.Load(primary, fallback);
            Assert.That(first.templateCreated, Is.True);
            Assert.That(first.usedFallbackLocation, Is.True);
            Assert.That(first.path, Is.EqualTo(Path.Combine(fallback, SrpExperimentSettingsFile.FileName)));
            Assert.That(first.warnings.Count, Is.EqualTo(1));

            File.WriteAllText(first.path, "{ \"enemyAiEnabled\": false }");
            var second = SrpExperimentSettingsFile.Load(primary, fallback);
            Assert.That(second.usedFallbackLocation, Is.True);
            Assert.That(second.warnings, Is.Empty);
            Assert.That(second.settings.enemyAiEnabled, Is.False);
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [TestCase(TestName = "설정 파일: 깨진 파일은 덮어쓰지 않고 전부 기본값과 오류를 돌려준다")]
    public void SettingsFile_BrokenFileIsKept()
    {
        string root = NewTempDir();
        try
        {
            string path = Path.Combine(root, SrpExperimentSettingsFile.FileName);
            File.WriteAllText(path, "{ \"fog\": ");
            var result = SrpExperimentSettingsFile.Load(root, Path.Combine(root, "persistent"));
            Assert.That(result.HasError, Is.True);
            Assert.That(result.path, Is.EqualTo(path));
            Assert.That(result.templateCreated, Is.False);
            Assert.That(result.settings.SameAs(SrpExperimentSettings.CreateDefault()), Is.True);
            Assert.That(File.ReadAllText(path), Is.EqualTo("{ \"fog\": "), "사용자 파일을 덮어썼습니다.");
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    // ── 지금 설정에 넣기 ─────────────────────────────────────────────────────

    [TestCase(TestName = "실험 설정: 지금 설정에 넣으면 로비 값과 AI 기준이 바뀌고, 읽어 오면 같은 값이며 복사본이다")]
    public void Settings_ApplyAndCaptureGameSettings()
    {
        var saved = SrpGameSettings.CaptureExperimentSettings();
        try
        {
            var custom = SrpExperimentSettings.CreateDefault();
            custom.enemyAiEnabled = false;
            custom.rewindLimit = 3;
            custom.moveRule.movesPerActivation = 2;
            custom.fogEnabled = true;
            custom.fogSightRange = 9;
            custom.aiTuning.dangerousTilePenalty = 80;

            SrpGameSettings.ApplyExperimentSettings(custom);
            Assert.That(SrpGameSettings.EnemyAiEnabled, Is.False);
            Assert.That(SrpGameSettings.RewindLimit, Is.EqualTo(3));
            Assert.That(SrpGameSettings.MoveRule.movesPerActivation, Is.EqualTo(2));
            Assert.That(SrpGameSettings.FogSightRange, Is.EqualTo(9));
            Assert.That(SrpGameSettings.AiTuning.dangerousTilePenalty, Is.EqualTo(80));
            Assert.That(SrpGameSettings.CaptureExperimentSettings().SameAs(custom), Is.True);

            // 넣은 뒤 원본을 바꿔도 지금 설정은 그대로다(복사).
            custom.moveRule.movesPerActivation = 1;
            custom.aiTuning.dangerousTilePenalty = 10;
            Assert.That(SrpGameSettings.MoveRule.movesPerActivation, Is.EqualTo(2));
            Assert.That(SrpGameSettings.AiTuning.dangerousTilePenalty, Is.EqualTo(80));

            // 안개 설정은 기존 규칙대로 적 AI 끔(핫시트)이면 FogInHotseat를 따른다.
            Assert.That(SrpGameSettings.BuildFogRule().enabled, Is.False);
        }
        finally
        {
            SrpGameSettings.ApplyExperimentSettings(saved);
        }
    }

    [TestCase(TestName = "실험 설정: 로비 요약 문구가 값을 보여 준다")]
    public void Settings_DescribeForLobby()
    {
        var s = SrpExperimentSettings.CreateDefault();
        Assert.That(s.DescribeRules(), Is.EqualTo("적 AI 켬 · 되감기 무제한 · 이동 짧게/길게 1회 ×2 · 안개 끔"));
        Assert.That(s.DescribeAi(), Does.StartWith("AI 위험 회피: 기본("));
        s.fogEnabled = true;
        s.fogSightRange = 5;
        s.moveRule.mode = SrpMoveMode.Legacy;
        s.aiTuning.avoidDangerHpPercent = 30;
        Assert.That(s.DescribeRules(), Does.Contain("이동 기존").And.Contains("안개 켬(시야 5)"));
        Assert.That(s.DescribeAi(), Is.EqualTo("AI 위험 회피: 사격 역할 예, HP 30% 이하, 감점 150"));
    }

    // ── AI 판단 기준 규칙 객체 ───────────────────────────────────────────────

    [TestCase(TestName = "AI 기준: 전투 상태 스냅숏에 복사되고 복사본끼리 값을 공유하지 않는다")]
    public void AiTuning_IsPartOfSnapshot()
    {
        var state = SrpM1Phase11Tests.CreateFragileState(out _, out _);
        state.AiTuning = new SrpAiTuning { avoidDangerForShooters = false, avoidDangerHpPercent = 20, dangerousTilePenalty = 70 };
        var copy = state.Clone();
        Assert.That(copy.AiTuning, Is.Not.SameAs(state.AiTuning));
        Assert.That(copy.AiTuning.avoidDangerForShooters, Is.False);
        Assert.That(copy.AiTuning.avoidDangerHpPercent, Is.EqualTo(20));
        Assert.That(copy.AiTuning.dangerousTilePenalty, Is.EqualTo(70));

        copy.AiTuning.dangerousTilePenalty = 999;
        Assert.That(state.AiTuning.dangerousTilePenalty, Is.EqualTo(70));

        state.AiTuning = null;
        Assert.That(state.Clone().AiTuning.IsDefault, Is.True, "null이면 기본값으로 복사한다");
        Assert.That(SrpEnemyAi.GetTuning(state).IsDefault, Is.True);
        Assert.That(SrpEnemyAi.GetTuning(null).IsDefault, Is.True);
    }

    [TestCase(TestName = "AI 기준: 범위 밖 값은 판단에 쓸 때 경계로 맞춘다")]
    public void AiTuning_ClampsWhenRead()
    {
        var odd = new SrpAiTuning { avoidDangerHpPercent = 250, dangerousTilePenalty = -3 };
        Assert.That(odd.AvoidDangerHpPercent, Is.EqualTo(100));
        Assert.That(odd.DangerousTilePenalty, Is.EqualTo(0));
    }

    [TestCase(TestName = "AI 기준: 사격 역할 회피를 끄면 사격수가 위험한 칸으로도 다가간다")]
    public void AiTuning_ShooterAvoidanceCanBeTurnedOff()
    {
        var state = SrpM1Phase11Tests.CreateFragileState(out var shooter, out _);
        var careful = SrpEnemyAi.Decide(state, shooter, 3, false);
        Assert.That(careful.type == SrpEnemyAiActionType.Move && careful.x >= 3, Is.False, "기본값에서는 피해야 합니다.");

        state.AiTuning = new SrpAiTuning { avoidDangerForShooters = false };
        var plain = SrpEnemyAi.Decide(state, shooter, 3, false);
        Assert.That(plain.type, Is.EqualTo(SrpEnemyAiActionType.Move));
        Assert.That(plain.x, Is.GreaterThanOrEqualTo(3));
    }

    [TestCase(TestName = "AI 기준: HP 비율 기준을 낮추면 HP 절반인 유닛이 공격하러 나선다")]
    public void AiTuning_HpPercentChangesFragility()
    {
        var state = SrpM1Phase11Tests.CreateLowHpState(out var unit, out var target);
        unit.hp = 15; // 30의 50%
        var careful = SrpEnemyAi.Decide(state, unit, 4, false);
        Assert.That(careful.type == SrpEnemyAiActionType.Move
            && SrpM1Phase11Tests.Chebyshev(careful.x, careful.y, target.anchorX, target.anchorY) <= 1, Is.False,
            "기본값(50%)에서는 HP 절반이면 피해야 합니다.");

        state.AiTuning = new SrpAiTuning { avoidDangerHpPercent = 40 };
        var attack = SrpEnemyAi.Decide(state, unit, 4, false);
        Assert.That(attack.type, Is.EqualTo(SrpEnemyAiActionType.Move));
        Assert.That(SrpM1Phase11Tests.Chebyshev(attack.x, attack.y, target.anchorX, target.anchorY), Is.EqualTo(1));
    }

    [TestCase(TestName = "AI 기준: 시뮬레이션은 기준을 넣지 않아도 기본값을 넣은 것과 같은 결과다")]
    public void AiTuning_SimulationDefaultIsUnchanged()
    {
        var implicitDefault = RunSim(null, SrpMoveRule.CreateDefault());
        var explicitDefault = RunSim(SrpAiTuning.CreateDefault(), SrpMoveRule.CreateDefault());
        AssertSameReport(implicitDefault, explicitDefault);

        var legacyImplicit = RunSim(null, SrpMoveRule.CreateLegacy());
        var legacyExplicit = RunSim(SrpAiTuning.CreateDefault(), SrpMoveRule.CreateLegacy());
        AssertSameReport(legacyImplicit, legacyExplicit);
    }

    // ── 도움 함수 ────────────────────────────────────────────────────────────

    static int ReadInt(SrpExperimentSettings s, string path)
    {
        switch (path)
        {
            case "fog.sightRange": return s.fogSightRange;
            case "rewind.limit": return s.rewindLimit;
            case "move.movesPerActivation": return s.moveRule.movesPerActivation;
            case "ai.avoidDangerHpPercent": return s.aiTuning.avoidDangerHpPercent;
            case "ai.dangerousTilePenalty": return s.aiTuning.dangerousTilePenalty;
        }
        throw new ArgumentException(path);
    }

    static string NewTempDir()
    {
        string dir = Path.Combine(Path.GetTempPath(), "srpg-settings-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        return dir;
    }

    static SrpSimReport RunSim(SrpAiTuning tuning, SrpMoveRule moveRule)
    {
        var config = new SrpBattleSimConfig
        {
            mapPreset = SrpMapPreset.M1QaIntegrated,
            trials = 6,
            maxRounds = 24,
            baseSeed = 20261130,
            sampleSeedCount = 1,
            owner0Policy = new SrpHeuristicAiPolicy(),
            owner1Policy = new SrpHeuristicAiPolicy(),
            thresholds = SrpSimThresholdConfig.Default(),
            moveRule = moveRule,
            aiTuning = tuning,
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
        Assert.That(b.actions.reloadsPerBattle, Is.EqualTo(a.actions.reloadsPerBattle));
        Assert.That(b.actions.overwatchArmsPerBattle, Is.EqualTo(a.actions.overwatchArmsPerBattle));
    }
}
