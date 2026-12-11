// 웹 데이터 에디터(tools/web-editor)가 쓰는 내장 기본 데이터(defaults.js)가 C# 기본값과 같은지 확인한다.
// Unity 프로젝트의 일부가 아니다(Assets 밖). 로직 테스트 프로젝트에서만 컴파일한다.
//
// 기본 스킬·유닛·맵 프리셋이나 실험 설정 키를 바꾸면 이 테스트가 실패한다. 그때 아래로 다시 만든다.
//   bash ./scripts/export-web-editor-defaults.sh
// (환경 변수 SRPG_WRITE_WEB_EDITOR_DEFAULTS=1이면 비교하지 않고 파일을 새로 쓴다.)
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Newtonsoft.Json.Serialization;
using NUnit.Framework;

public class WebEditorDefaultsTests
{
    const string RelativePath = "tools/web-editor/defaults.js";
    const string WriteEnv = "SRPG_WRITE_WEB_EDITOR_DEFAULTS";

    /// <summary>Unity JsonUtility처럼 public 필드만 쓰고(프로퍼티 제외) enum은 숫자로 쓴다.</summary>
    sealed class FieldsOnlyResolver : DefaultContractResolver
    {
        protected override List<MemberInfo> GetSerializableMembers(Type objectType)
        {
            return objectType.GetFields(BindingFlags.Public | BindingFlags.Instance).Cast<MemberInfo>().ToList();
        }

        protected override JsonProperty CreateProperty(MemberInfo member, MemberSerialization memberSerialization)
        {
            var property = base.CreateProperty(member, memberSerialization);
            property.Readable = true;
            property.Writable = true;
            return property;
        }
    }

    static readonly JsonSerializerSettings Settings = new JsonSerializerSettings
    {
        ContractResolver = new FieldsOnlyResolver(),
        Formatting = Formatting.Indented,
        NullValueHandling = NullValueHandling.Include,
    };

    public static string BuildDefaultsScript()
    {
        var root = new JObject();
        var serializer = JsonSerializer.Create(Settings);

        root["skills"] = JToken.FromObject(new SrpSkillDatabase
        {
            defaultsVersion = SrpDefaultSkills.Version,
            skills = SrpDefaultSkills.Create(),
        }, serializer);
        root["units"] = JToken.FromObject(new SrpUnitDatabase
        {
            defaultsVersion = SrpDefaultUnits.Version,
            units = SrpDefaultUnits.Create(),
        }, serializer);

        var maps = new JArray();
        foreach (SrpMapPreset preset in Enum.GetValues(typeof(SrpMapPreset)))
        {
            var entry = new JObject
            {
                ["preset"] = preset.ToString(),
                ["map"] = JToken.FromObject(SrpDefaultMaps.GetPreset(preset), serializer),
            };
            maps.Add(entry);
        }
        root["maps"] = maps;

        // 실험 설정은 게임이 처음 쓰는 템플릿(설명 '_키' 포함) 그대로다. 에디터는 여기서 키·기본값·설명을 읽는다.
        string template = SrpExperimentSettingsReader.BuildTemplate(SrpExperimentSettings.CreateDefault());
        root["settingsTemplate"] = JObject.Parse(template);
        root["settingsLimits"] = new JObject
        {
            ["rewind.limit"] = new JArray(SrpExperimentSettings.MinRewindLimit, SrpExperimentSettings.MaxRewindLimit),
            ["move.movesPerActivation"] = new JArray(SrpMoveRule.MinMovesPerActivation, SrpMoveRule.MaxMovesPerActivation),
            ["move.longRangeMultiplier"] = new JArray(SrpMoveRule.MinLongRangeMultiplier, SrpMoveRule.MaxLongRangeMultiplier),
            ["fog.sightRange"] = new JArray(SrpFogRule.MinSightRange, SrpFogRule.MaxSightRange),
            ["ai.avoidDangerHpPercent"] = new JArray(SrpAiTuning.MinAvoidDangerHpPercent, SrpAiTuning.MaxAvoidDangerHpPercent),
            ["ai.dangerousTilePenalty"] = new JArray(SrpAiTuning.MinDangerousTilePenalty, SrpAiTuning.MaxDangerousTilePenalty),
            ["combat.dodgeBaseChancePercent"] = new JArray(SrpCombatTuning.MinDodgeBaseChancePercent, SrpCombatTuning.MaxDodgeBaseChancePercent),
        };
        root["victoryConditionTypes"] = new JArray(SrpVictoryConditionTypes.BuiltIn);

        var sb = new StringBuilder();
        sb.Append("// 자동 생성 파일입니다. 직접 고치지 마세요.\n");
        sb.Append("// C# 기본값(SrpDefaultSkills, SrpDefaultUnits, SrpDefaultMaps, SrpExperimentSettingsReader)에서 만듭니다.\n");
        sb.Append("// 다시 만들기: bash ./scripts/export-web-editor-defaults.sh\n");
        sb.Append("window.SRPG_DEFAULTS = ");
        sb.Append(root.ToString(Formatting.Indented).Replace("\r\n", "\n"));
        sb.Append(";\n");
        return sb.ToString();
    }

    static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
        while (dir != null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "AGENTS.md")) && Directory.Exists(Path.Combine(dir.FullName, "Assets")))
                return dir.FullName;
            dir = dir.Parent;
        }
        return null;
    }

    [Test]
    public void DefaultsScript_MatchesCSharpDefaults()
    {
        string repo = FindRepoRoot();
        Assert.That(repo, Is.Not.Null, "저장소 루트를 찾지 못했습니다.");
        string path = Path.Combine(repo, RelativePath);
        string expected = BuildDefaultsScript();

        if (Environment.GetEnvironmentVariable(WriteEnv) == "1")
        {
            File.WriteAllText(path, expected, new UTF8Encoding(false));
            Assert.Pass($"{RelativePath}를 새로 썼습니다.");
        }

        Assert.That(File.Exists(path), Is.True, $"{RelativePath}가 없습니다. bash ./scripts/export-web-editor-defaults.sh 로 만드세요.");
        string actual = File.ReadAllText(path).Replace("\r\n", "\n");
        Assert.That(actual == expected, Is.True,
            $"{RelativePath}가 C# 기본값과 다릅니다. 기본 데이터를 바꿨다면 bash ./scripts/export-web-editor-defaults.sh 로 다시 만드세요.");
    }
}
