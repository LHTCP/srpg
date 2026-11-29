using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

/// <summary>
/// 실험 설정(13차): 기획이 정해지지 않아 설정으로 둔 규칙과 AI 값을 빌드 없이 바꿔 보는 설정 묶음(정규화된 값).
/// 설정 파일(srpg-settings.json, <see cref="SrpExperimentSettingsFile"/>)을 읽어 만들고, 로비에 들어올 때
/// <see cref="SrpGameSettings"/>의 시작값으로 넣는다. 로비 버튼은 그 위에서 이번 실행 동안만 바꾼다.
/// 기본값은 12차까지의 코드 기본값과 같다. 설정 파일이 없거나 기본값이면 동작이 그전과 같다.
/// </summary>
public sealed class SrpExperimentSettings
{
    public const int MinRewindLimit = SrpRewindBudget.Unlimited;
    public const int MaxRewindLimit = 99;

    public bool enemyAiEnabled = true;
    public int rewindLimit = SrpRewindBudget.Unlimited;
    public bool rewindPerSideInHotseat = false;
    public SrpMoveRule moveRule = SrpMoveRule.CreateDefault();
    public bool fogEnabled = false;
    public int fogSightRange = SrpFogRule.DefaultSightRange;
    public bool fogInHotseat = false;
    public SrpAiTuning aiTuning = SrpAiTuning.CreateDefault();
    public SrpCombatTuning combatTuning = SrpCombatTuning.CreateDefault();

    public static SrpExperimentSettings CreateDefault()
    {
        return new SrpExperimentSettings();
    }

    public SrpExperimentSettings Clone()
    {
        var copy = (SrpExperimentSettings)MemberwiseClone();
        copy.moveRule = moveRule != null ? moveRule.Clone() : SrpMoveRule.CreateDefault();
        copy.aiTuning = aiTuning != null ? aiTuning.Clone() : SrpAiTuning.CreateDefault();
        copy.combatTuning = combatTuning != null ? combatTuning.Clone() : SrpCombatTuning.CreateDefault();
        return copy;
    }

    /// <summary>모든 값이 같은가(테스트와 "기본값인가" 판단용).</summary>
    public bool SameAs(SrpExperimentSettings other)
    {
        if (other == null)
            return false;
        var m = moveRule ?? SrpMoveRule.CreateDefault();
        var om = other.moveRule ?? SrpMoveRule.CreateDefault();
        var a = aiTuning ?? SrpAiTuning.CreateDefault();
        var oa = other.aiTuning ?? SrpAiTuning.CreateDefault();
        var c = combatTuning ?? SrpCombatTuning.CreateDefault();
        var oc = other.combatTuning ?? SrpCombatTuning.CreateDefault();
        return enemyAiEnabled == other.enemyAiEnabled
            && SrpRewindBudget.Normalize(rewindLimit) == SrpRewindBudget.Normalize(other.rewindLimit)
            && rewindPerSideInHotseat == other.rewindPerSideInHotseat
            && m.mode == om.mode
            && m.movesPerActivation == om.movesPerActivation
            && m.longRangeMultiplier == om.longRangeMultiplier
            && m.endActivationAfterLongMove == om.endActivationAfterLongMove
            && fogEnabled == other.fogEnabled
            && fogSightRange == other.fogSightRange
            && fogInHotseat == other.fogInHotseat
            && a.avoidDangerForShooters == oa.avoidDangerForShooters
            && a.avoidDangerHpPercent == oa.avoidDangerHpPercent
            && a.dangerousTilePenalty == oa.dangerousTilePenalty
            && c.parryEnabled == oc.parryEnabled
            && c.dodgeEnabled == oc.dodgeEnabled
            && c.dodgeBaseChancePercent == oc.dodgeBaseChancePercent
            && c.directionalBonusEnabled == oc.directionalBonusEnabled;
    }

    /// <summary>로비 요약 첫 줄: 적 AI, 되감기, 이동, 안개.</summary>
    public string DescribeRules()
    {
        var m = moveRule ?? SrpMoveRule.CreateDefault();
        string move = m.IsLegacy
            ? "기존"
            : $"짧게/길게 {m.MovesPerActivation}회 ×{m.LongRangeMultiplier.ToString("0.##", CultureInfo.InvariantCulture)}"
              + (m.endActivationAfterLongMove ? "" : " 긴 이동 뒤 계속");
        string fog = fogEnabled
            ? $"켬(시야 {fogSightRange}{(fogInHotseat ? ", 핫시트 포함" : "")})"
            : "끔";
        string rewind = SrpRewindBudget.DescribeLimit(rewindLimit) + (rewindPerSideInHotseat ? "(핫시트 진영별)" : "");
        return $"적 AI {(enemyAiEnabled ? "켬" : "끔")} · 되감기 {rewind} · 이동 {move} · 안개 {fog}{DescribeCombat()}";
    }

    /// <summary>전투 반응 규칙 요약. 기본값이면 빈 문자열이라 로비 요약이 그전과 같다.</summary>
    string DescribeCombat()
    {
        var c = combatTuning ?? SrpCombatTuning.CreateDefault();
        if (c.IsDefault)
            return "";
        var parts = new List<string>();
        if (!c.parryEnabled)
            parts.Add("패링 끔");
        if (!c.dodgeEnabled)
            parts.Add("회피 끔");
        else if (c.dodgeBaseChancePercent != SrpCombatTuning.DefaultDodgeBaseChancePercent)
            parts.Add($"회피 {c.DodgeBaseChancePercent}%");
        if (!c.directionalBonusEnabled)
            parts.Add("측후면 보너스 끔");
        return " · " + string.Join(", ", parts);
    }

    /// <summary>로비 요약 둘째 줄: AI 위험 회피 기준.</summary>
    public string DescribeAi()
    {
        var a = aiTuning ?? SrpAiTuning.CreateDefault();
        string body = $"사격 역할 {(a.avoidDangerForShooters ? "예" : "아니오")}, HP {a.AvoidDangerHpPercent}% 이하, 감점 {a.DangerousTilePenalty}";
        return a.IsDefault ? $"AI 위험 회피: 기본({body})" : $"AI 위험 회피: {body}";
    }
}

/// <summary>
/// 설정 파일에서 읽힌 값(정규화 전). 파일에 없거나 형식이 틀린 키는 null이다.
/// <see cref="SrpExperimentSettingsReader.Normalize"/>가 범위를 맞추고 기본값을 채워 <see cref="SrpExperimentSettings"/>로 만든다.
/// </summary>
public sealed class SrpExperimentSettingsDto
{
    public int? version;
    public bool? enemyAiEnabled;
    public int? rewindLimit;
    public bool? rewindPerSideInHotseat;
    public string moveMode;
    public int? movesPerActivation;
    public double? longRangeMultiplier;
    public bool? endActivationAfterLongMove;
    public bool? fogEnabled;
    public int? fogSightRange;
    public bool? fogInHotseat;
    public bool? aiAvoidDangerForShooters;
    public int? aiAvoidDangerHpPercent;
    public int? aiDangerousTilePenalty;
    public bool? combatParryEnabled;
    public bool? combatDodgeEnabled;
    public int? combatDodgeBaseChancePercent;
    public bool? combatDirectionalBonusEnabled;
}

/// <summary>설정 파일을 읽은 결과. 오류가 있으면 <see cref="settings"/>는 전부 기본값이다.</summary>
public sealed class SrpExperimentSettingsLoadResult
{
    public SrpExperimentSettings settings = SrpExperimentSettings.CreateDefault();
    public readonly List<string> warnings = new List<string>();
    /// <summary>파일을 읽지 못했거나 JSON이 깨졌을 때의 오류. 이때는 전부 기본값을 쓴다.</summary>
    public string error;
    /// <summary>읽은(또는 템플릿을 쓴) 파일 경로. 어느 곳에도 쓰지 못했으면 null.</summary>
    public string path;
    /// <summary>파일이 없어 이번에 기본값 템플릿을 새로 썼는가.</summary>
    public bool templateCreated;
    /// <summary>실행 파일 옆(프로젝트 루트)이 아니라 대체 위치(persistentDataPath)를 썼는가.</summary>
    public bool usedFallbackLocation;

    public bool HasError => error != null;
}

/// <summary>
/// 설정 파일 내용(JSON 문자열) → 읽힌 값(<see cref="SrpExperimentSettingsDto"/>) → 정규화된 설정(순수 로직, 13차).
/// 범위 밖의 값은 경계로 맞추고 경고, 모르는 키는 무시하고 경고, 형식이 틀린 값은 그 키만 기본값으로 두고 경고,
/// JSON이 깨졌으면 전부 기본값과 오류. '_'로 시작하는 키는 설명이라 읽지 않는다. 기본값 템플릿도 여기서 만든다.
/// </summary>
public static class SrpExperimentSettingsReader
{
    public const int CurrentVersion = 1;

    enum ValueKind { Bool, Int, Number, Text }

    sealed class FieldSpec
    {
        public string section;
        public string key;
        public ValueKind kind;
        public Action<SrpExperimentSettingsDto, object> assign;
        public Func<SrpExperimentSettings, string> format;
        public string help;

        public string Path => section.Length == 0 ? key : section + "." + key;
    }

    static readonly string[] Sections = { "rewind", "move", "fog", "ai", "combat" };

    static readonly FieldSpec[] Fields =
    {
        new FieldSpec
        {
            section = "", key = "version", kind = ValueKind.Int,
            assign = (d, v) => d.version = (int)(double)v,
            format = s => CurrentVersion.ToString(CultureInfo.InvariantCulture),
            help = null,
        },
        new FieldSpec
        {
            section = "", key = "enemyAiEnabled", kind = ValueKind.Bool,
            assign = (d, v) => d.enemyAiEnabled = (bool)v,
            format = s => Bool(s.enemyAiEnabled),
            help = "true = 적 진영을 AI가 조작한다(기본). false = 두 진영을 직접 조작한다(핫시트). 로비 '적 AI' 버튼의 시작값.",
        },
        new FieldSpec
        {
            section = "rewind", key = "limit", kind = ValueKind.Int,
            assign = (d, v) => d.rewindLimit = (int)(double)v,
            format = s => Int(SrpRewindBudget.Normalize(s.rewindLimit)),
            help = "한 판의 되감기 횟수. -1 = 무제한(기본), 0 = 끔, 1~99 = 그 횟수. 로비 '되감기' 버튼의 시작값(버튼은 끔/3/5/10/무제한을 돈다). 9차.",
        },
        new FieldSpec
        {
            section = "rewind", key = "perSideInHotseat", kind = ValueKind.Bool,
            assign = (d, v) => d.rewindPerSideInHotseat = (bool)v,
            format = s => Bool(s.rewindPerSideInHotseat),
            help = "핫시트에서 되감기 횟수를 진영별로 셀지. false = 두 진영이 하나를 같이 쓴다(기본). true = 진영마다 limit회, 자기 행동만 되감는다.",
        },
        new FieldSpec
        {
            section = "move", key = "mode", kind = ValueKind.Text,
            assign = (d, v) => d.moveMode = (string)v,
            format = s => Quote(ModeName(s.moveRule != null ? s.moveRule.mode : SrpMoveMode.ShortLong)),
            help = "\"ShortLong\" = 짧은 이동(AP 1)/긴 이동(AP 2)(기본). \"Legacy\" = 9차까지의 이동력 나눠 쓰기. 기획 Q25~Q28.",
        },
        new FieldSpec
        {
            section = "move", key = "movesPerActivation", kind = ValueKind.Int,
            assign = (d, v) => d.movesPerActivation = (int)(double)v,
            format = s => Int(s.moveRule != null ? s.moveRule.movesPerActivation : 1),
            help = "(ShortLong) 활성화당 이동 횟수, 1~2. 기본 1.",
        },
        new FieldSpec
        {
            section = "move", key = "longRangeMultiplier", kind = ValueKind.Number,
            assign = (d, v) => d.longRangeMultiplier = (double)v,
            format = s => Number(s.moveRule != null ? s.moveRule.longRangeMultiplier : 2f),
            help = "(ShortLong) 긴 이동 거리 = 이동력 × 이 값(내림), 1~4. 기본 2. 크면 접촉이 빨라져 전투가 짧아진다.",
        },
        new FieldSpec
        {
            section = "move", key = "endActivationAfterLongMove", kind = ValueKind.Bool,
            assign = (d, v) => d.endActivationAfterLongMove = (bool)v,
            format = s => Bool(s.moveRule == null || s.moveRule.endActivationAfterLongMove),
            help = "(ShortLong) 긴 이동 뒤 활성화를 끝낼지. 기본 true. false면 AP를 쓰지 않는 행동은 이어서 할 수 있다.",
        },
        new FieldSpec
        {
            section = "fog", key = "enabled", kind = ValueKind.Bool,
            assign = (d, v) => d.fogEnabled = (bool)v,
            format = s => Bool(s.fogEnabled),
            help = "전장의 안개. 기본 false. 로비 '안개' 버튼의 시작값. 기획 Q34.",
        },
        new FieldSpec
        {
            section = "fog", key = "sightRange", kind = ValueKind.Int,
            assign = (d, v) => d.fogSightRange = (int)(double)v,
            format = s => Int(s.fogSightRange),
            help = "시야 거리(체비셰프 칸 수), 1~20. 기본 7. 측정에서 시야 5와 7 사이에 승률 방향이 뒤집혔다.",
        },
        new FieldSpec
        {
            section = "fog", key = "inHotseat", kind = ValueKind.Bool,
            assign = (d, v) => d.fogInHotseat = (bool)v,
            format = s => Bool(s.fogInHotseat),
            help = "핫시트에서도 안개를 쓸지. 기본 false(차례를 넘길 때 화면을 가리지 않아 의미가 적다).",
        },
        new FieldSpec
        {
            section = "ai", key = "avoidDangerForShooters", kind = ValueKind.Bool,
            assign = (d, v) => d.aiAvoidDangerForShooters = (bool)v,
            format = s => Bool(s.aiTuning == null || s.aiTuning.avoidDangerForShooters),
            help = "사격 역할(주무장 총기)은 다음 적 차례에 쓰러질 수 있는 칸을 피한다. 기본 true. 기획 Q30.",
        },
        new FieldSpec
        {
            section = "ai", key = "avoidDangerHpPercent", kind = ValueKind.Int,
            assign = (d, v) => d.aiAvoidDangerHpPercent = (int)(double)v,
            format = s => Int(s.aiTuning != null ? s.aiTuning.avoidDangerHpPercent : SrpAiTuning.DefaultAvoidDangerHpPercent),
            help = "HP가 최대치의 이 비율(%) 이하인 유닛도 위험한 칸을 피한다. 0~100, 0 = 쓰지 않는다. 기본 50.",
        },
        new FieldSpec
        {
            section = "ai", key = "dangerousTilePenalty", kind = ValueKind.Int,
            assign = (d, v) => d.aiDangerousTilePenalty = (int)(double)v,
            format = s => Int(s.aiTuning != null ? s.aiTuning.dangerousTilePenalty : SrpAiTuning.DefaultDangerousTilePenalty),
            help = "위험한 칸에 설 때의 감점, 0~1000. 기본 150(공격 칸 가산 100보다 크고 처단 200보다 작다). 0이면 칸을 고를 때 감점하지 않는다.",
        },
        new FieldSpec
        {
            section = "combat", key = "parryEnabled", kind = ValueKind.Bool,
            assign = (d, v) => d.combatParryEnabled = (bool)v,
            format = s => Bool(s.combatTuning == null || s.combatTuning.parryEnabled),
            help = "패링(ParryUser 태그 유닛이 정면 근접 공격을 받아치는 반응). 기본 true. false면 패링이 나오지 않는다.",
        },
        new FieldSpec
        {
            section = "combat", key = "dodgeEnabled", kind = ValueKind.Bool,
            assign = (d, v) => d.combatDodgeEnabled = (bool)v,
            format = s => Bool(s.combatTuning == null || s.combatTuning.dodgeEnabled),
            help = "회피(공격 태세 유닛이 원거리 공격을 RP로 피하는 반응). 기본 true. false면 회피 시도가 없다.",
        },
        new FieldSpec
        {
            section = "combat", key = "dodgeBaseChancePercent", kind = ValueKind.Int,
            assign = (d, v) => d.combatDodgeBaseChancePercent = (int)(double)v,
            format = s => Int(s.combatTuning != null ? s.combatTuning.dodgeBaseChancePercent : SrpCombatTuning.DefaultDodgeBaseChancePercent),
            help = "회피 기준 성공률(%), 0~100. 기본 50. 측면 -15, 후면 -30, 속도 차 1마다 2를 더한 뒤 10~80으로 자른다.",
        },
        new FieldSpec
        {
            section = "combat", key = "directionalBonusEnabled", kind = ValueKind.Bool,
            assign = (d, v) => d.combatDirectionalBonusEnabled = (bool)v,
            format = s => Bool(s.combatTuning == null || s.combatTuning.directionalBonusEnabled),
            help = "측면(+1/+1)·후면(+2/+2) 공격 추가 피해. 기본 true. false면 방향과 관계없이 같은 피해다(회피 확률 감점은 그대로).",
        },
    };

    const string TopHelp =
        "SRPG 실험 설정. 고친 뒤 로비의 '설정 다시 읽기'를 누르거나 게임을 다시 켜면 시작값이 된다. "
        + "'_'로 시작하는 키는 설명이라 읽지 않는다. 파일을 지우면 다음 실행 때 기본값으로 다시 만든다. "
        + "자세한 설명: 저장소 docs/srpg/SRPG_실험_설정_가이드.md";

    /// <summary>설정 파일 내용을 읽어 정규화한다. 경로 등 파일 정보는 비워 둔다.</summary>
    public static SrpExperimentSettingsLoadResult Parse(string json)
    {
        var result = new SrpExperimentSettingsLoadResult();
        if (string.IsNullOrWhiteSpace(json))
        {
            result.error = "설정 파일이 비어 있습니다. 전부 기본값을 씁니다.";
            return result;
        }
        if (!SrpMiniJson.TryParse(json, out object root, out string parseError))
        {
            result.error = $"설정 파일 JSON 오류({parseError}) 전부 기본값을 씁니다.";
            return result;
        }
        if (!(root is SrpMiniJson.JsonObject obj))
        {
            result.error = "설정 파일의 맨 바깥은 { } 객체여야 합니다. 전부 기본값을 씁니다.";
            return result;
        }
        var dto = ReadDto(obj, result.warnings);
        result.settings = Normalize(dto, result.warnings);
        return result;
    }

    /// <summary>JSON 객체에서 아는 키를 읽는다. 모르는 키, 형식이 틀린 값, 중복 키는 경고로 남긴다.</summary>
    public static SrpExperimentSettingsDto ReadDto(SrpMiniJson.JsonObject root, List<string> warnings)
    {
        var dto = new SrpExperimentSettingsDto();
        var seen = new HashSet<string>();
        foreach (var member in root.members)
        {
            if (IsComment(member.Key))
                continue;
            if (Array.IndexOf(Sections, member.Key) >= 0)
            {
                if (!(member.Value is SrpMiniJson.JsonObject section))
                {
                    warnings.Add($"{member.Key}: {{ }} 객체여야 합니다(받은 값: {Show(member.Value)}). 이 묶음은 기본값을 씁니다.");
                    continue;
                }
                foreach (var inner in section.members)
                {
                    if (IsComment(inner.Key))
                        continue;
                    ReadField(dto, member.Key, inner.Key, inner.Value, seen, warnings);
                }
                continue;
            }
            ReadField(dto, "", member.Key, member.Value, seen, warnings);
        }
        return dto;
    }

    static void ReadField(SrpExperimentSettingsDto dto, string section, string key, object value, HashSet<string> seen, List<string> warnings)
    {
        string path = section.Length == 0 ? key : section + "." + key;
        FieldSpec spec = Find(section, key);
        if (spec == null)
        {
            warnings.Add($"{path}: 모르는 키라 무시합니다.{SuggestKey(section, key)}");
            return;
        }
        if (!seen.Add(path))
            warnings.Add($"{path}: 두 번 적혀 있어 뒤의 값을 씁니다.");
        if (!MatchesKind(spec.kind, value))
        {
            warnings.Add($"{path}: {KindName(spec.kind)}이어야 합니다(받은 값: {Show(value)}). 기본값을 씁니다.");
            return;
        }
        spec.assign(dto, value);
    }

    /// <summary>읽힌 값의 범위를 맞추고 빠진 값은 기본값으로 채운다.</summary>
    public static SrpExperimentSettings Normalize(SrpExperimentSettingsDto dto, List<string> warnings)
    {
        var s = SrpExperimentSettings.CreateDefault();
        if (dto == null)
            return s;

        if (dto.version.HasValue && dto.version.Value != CurrentVersion)
            warnings.Add($"version: {dto.version.Value}은(는) 모르는 버전입니다(지금은 {CurrentVersion}). 아는 키만 읽습니다.");

        if (dto.enemyAiEnabled.HasValue)
            s.enemyAiEnabled = dto.enemyAiEnabled.Value;

        if (dto.rewindLimit.HasValue)
            s.rewindLimit = ClampInt(dto.rewindLimit.Value,
                SrpExperimentSettings.MinRewindLimit, SrpExperimentSettings.MaxRewindLimit, "rewind.limit", warnings);
        if (dto.rewindPerSideInHotseat.HasValue)
            s.rewindPerSideInHotseat = dto.rewindPerSideInHotseat.Value;

        if (dto.moveMode != null)
        {
            if (TryParseMode(dto.moveMode, out SrpMoveMode mode))
                s.moveRule.mode = mode;
            else
                warnings.Add($"move.mode: \"{dto.moveMode}\"은(는) 모르는 방식입니다(\"ShortLong\" 또는 \"Legacy\"). 기본값 \"{ModeName(s.moveRule.mode)}\"을 씁니다.");
        }
        if (dto.movesPerActivation.HasValue)
            s.moveRule.movesPerActivation = ClampInt(dto.movesPerActivation.Value,
                SrpMoveRule.MinMovesPerActivation, SrpMoveRule.MaxMovesPerActivation, "move.movesPerActivation", warnings);
        if (dto.longRangeMultiplier.HasValue)
        {
            double v = dto.longRangeMultiplier.Value;
            double clamped = Math.Max(SrpMoveRule.MinLongRangeMultiplier, Math.Min(SrpMoveRule.MaxLongRangeMultiplier, v));
            if (clamped != v)
                warnings.Add($"move.longRangeMultiplier: {Number(v)}은(는) 범위({Number(SrpMoveRule.MinLongRangeMultiplier)}~{Number(SrpMoveRule.MaxLongRangeMultiplier)}) 밖이라 {Number(clamped)}로 맞춥니다.");
            s.moveRule.longRangeMultiplier = (float)clamped;
        }
        if (dto.endActivationAfterLongMove.HasValue)
            s.moveRule.endActivationAfterLongMove = dto.endActivationAfterLongMove.Value;

        if (dto.fogEnabled.HasValue)
            s.fogEnabled = dto.fogEnabled.Value;
        if (dto.fogSightRange.HasValue)
            s.fogSightRange = ClampInt(dto.fogSightRange.Value, SrpFogRule.MinSightRange, SrpFogRule.MaxSightRange, "fog.sightRange", warnings);
        if (dto.fogInHotseat.HasValue)
            s.fogInHotseat = dto.fogInHotseat.Value;

        if (dto.aiAvoidDangerForShooters.HasValue)
            s.aiTuning.avoidDangerForShooters = dto.aiAvoidDangerForShooters.Value;
        if (dto.aiAvoidDangerHpPercent.HasValue)
            s.aiTuning.avoidDangerHpPercent = ClampInt(dto.aiAvoidDangerHpPercent.Value,
                SrpAiTuning.MinAvoidDangerHpPercent, SrpAiTuning.MaxAvoidDangerHpPercent, "ai.avoidDangerHpPercent", warnings);
        if (dto.aiDangerousTilePenalty.HasValue)
            s.aiTuning.dangerousTilePenalty = ClampInt(dto.aiDangerousTilePenalty.Value,
                SrpAiTuning.MinDangerousTilePenalty, SrpAiTuning.MaxDangerousTilePenalty, "ai.dangerousTilePenalty", warnings);

        if (dto.combatParryEnabled.HasValue)
            s.combatTuning.parryEnabled = dto.combatParryEnabled.Value;
        if (dto.combatDodgeEnabled.HasValue)
            s.combatTuning.dodgeEnabled = dto.combatDodgeEnabled.Value;
        if (dto.combatDodgeBaseChancePercent.HasValue)
            s.combatTuning.dodgeBaseChancePercent = ClampInt(dto.combatDodgeBaseChancePercent.Value,
                SrpCombatTuning.MinDodgeBaseChancePercent, SrpCombatTuning.MaxDodgeBaseChancePercent, "combat.dodgeBaseChancePercent", warnings);
        if (dto.combatDirectionalBonusEnabled.HasValue)
            s.combatTuning.directionalBonusEnabled = dto.combatDirectionalBonusEnabled.Value;
        return s;
    }

    /// <summary>
    /// 주어진 값(보통 기본값)으로 설정 파일 템플릿을 만든다. 각 값 바로 뒤에 '_키' 설명을 둔다(JSON에는 주석이 없다).
    /// 이 템플릿을 그대로 읽으면 경고 없이 같은 값이 나온다(테스트로 확인).
    /// </summary>
    public static string BuildTemplate(SrpExperimentSettings values)
    {
        if (values == null)
            values = SrpExperimentSettings.CreateDefault();
        var sb = new StringBuilder();
        sb.Append("{\n");
        sb.Append("  \"_help\": ").Append(Quote(TopHelp)).Append(",\n");
        bool first = true;
        foreach (var spec in Fields)
        {
            if (spec.section.Length != 0)
                continue;
            AppendField(sb, spec, values, "  ", ref first);
        }
        foreach (string section in Sections)
        {
            sb.Append(",\n  ").Append(Quote(section)).Append(": {\n");
            bool firstInner = true;
            foreach (var spec in Fields)
            {
                if (spec.section != section)
                    continue;
                AppendField(sb, spec, values, "    ", ref firstInner);
            }
            sb.Append("\n  }");
        }
        sb.Append("\n}\n");
        return sb.ToString();
    }

    static void AppendField(StringBuilder sb, FieldSpec spec, SrpExperimentSettings values, string indent, ref bool first)
    {
        if (!first)
            sb.Append(",\n");
        first = false;
        sb.Append(indent).Append(Quote(spec.key)).Append(": ").Append(spec.format(values));
        if (spec.help != null)
            sb.Append(",\n").Append(indent).Append(Quote("_" + spec.key)).Append(": ").Append(Quote(spec.help));
    }

    /// <summary>모든 설정 키(점 경로). 문서·테스트에서 키 목록을 맞춰 보는 데 쓴다.</summary>
    public static IEnumerable<string> AllKeyPaths()
    {
        foreach (var spec in Fields)
            yield return spec.Path;
    }

    public static string ModeName(SrpMoveMode mode)
    {
        return mode == SrpMoveMode.Legacy ? "Legacy" : "ShortLong";
    }

    static bool TryParseMode(string text, out SrpMoveMode mode)
    {
        string t = text.Trim();
        if (string.Equals(t, "ShortLong", StringComparison.OrdinalIgnoreCase))
        {
            mode = SrpMoveMode.ShortLong;
            return true;
        }
        if (string.Equals(t, "Legacy", StringComparison.OrdinalIgnoreCase))
        {
            mode = SrpMoveMode.Legacy;
            return true;
        }
        mode = SrpMoveMode.ShortLong;
        return false;
    }

    static int ClampInt(int value, int min, int max, string path, List<string> warnings)
    {
        if (value >= min && value <= max)
            return value;
        int clamped = value < min ? min : max;
        warnings.Add($"{path}: {value}은(는) 범위({min}~{max}) 밖이라 {clamped}(으)로 맞춥니다.");
        return clamped;
    }

    static FieldSpec Find(string section, string key)
    {
        foreach (var spec in Fields)
            if (spec.section == section && spec.key == key)
                return spec;
        return null;
    }

    /// <summary>대소문자만 다른 키나 다른 묶음에 있는 키를 알려 준다.</summary>
    static string SuggestKey(string section, string key)
    {
        foreach (var spec in Fields)
        {
            if (spec.section == section && string.Equals(spec.key, key, StringComparison.OrdinalIgnoreCase))
                return $" 대소문자가 다릅니다: \"{spec.key}\"?";
        }
        foreach (var spec in Fields)
        {
            if (spec.section != section && spec.section.Length != 0 && string.Equals(spec.key, key, StringComparison.OrdinalIgnoreCase))
                return $" \"{spec.section}\" 묶음 안에 있어야 하는 키입니다: {spec.Path}";
        }
        if (section.Length == 0)
        {
            foreach (string s in Sections)
                if (string.Equals(s, key, StringComparison.OrdinalIgnoreCase))
                    return $" 대소문자가 다릅니다: \"{s}\"?";
        }
        return "";
    }

    static bool IsComment(string key)
    {
        return key != null && key.StartsWith("_", StringComparison.Ordinal);
    }

    static bool MatchesKind(ValueKind kind, object value)
    {
        switch (kind)
        {
            case ValueKind.Bool:
                return value is bool;
            case ValueKind.Text:
                return value is string;
            case ValueKind.Number:
                return value is double;
            case ValueKind.Int:
                return value is double d && Math.Floor(d) == d && d >= -1e9 && d <= 1e9;
        }
        return false;
    }

    static string KindName(ValueKind kind)
    {
        switch (kind)
        {
            case ValueKind.Bool: return "true 또는 false";
            case ValueKind.Int: return "정수";
            case ValueKind.Number: return "숫자";
            default: return "문자열";
        }
    }

    static string Show(object value)
    {
        if (value == null)
            return "null";
        if (value is string text)
            return Quote(text.Length > 20 ? text.Substring(0, 20) + "…" : text);
        if (value is bool b)
            return Bool(b);
        if (value is double d)
            return Number(d);
        if (value is SrpMiniJson.JsonObject)
            return "{ … }";
        return "[ … ]";
    }

    static string Bool(bool value)
    {
        return value ? "true" : "false";
    }

    static string Int(int value)
    {
        return value.ToString(CultureInfo.InvariantCulture);
    }

    static string Number(double value)
    {
        string text = value.ToString("0.0##", CultureInfo.InvariantCulture);
        return text;
    }

    static string Quote(string text)
    {
        var sb = new StringBuilder(text.Length + 2);
        sb.Append('"');
        foreach (char c in text)
        {
            switch (c)
            {
                case '"': sb.Append("\\\""); break;
                case '\\': sb.Append("\\\\"); break;
                case '\n': sb.Append("\\n"); break;
                case '\r': sb.Append("\\r"); break;
                case '\t': sb.Append("\\t"); break;
                default:
                    if (c < ' ')
                        sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                    else
                        sb.Append(c);
                    break;
            }
        }
        sb.Append('"');
        return sb.ToString();
    }
}
