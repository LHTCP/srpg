using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 씬 전환 시 로비 → 전투 설정을 전달하는 정적 저장소.
/// Unity static 필드는 씬 로드 사이에도 유지된다.
/// </summary>
public static class SrpGameSettings
{
    /// <summary>전투 씬에서 사용할 내장 프리셋.</summary>
    public static SrpMapPreset SelectedPreset = SrpMapPreset.M1OpeningPrototype;
    public static bool HasSelectedPreset;

    /// <summary>로비에서 JSON으로 불러온 맵. null이면 SelectedPreset 사용.</summary>
    public static SrpMapFileV1 CustomMap = null;

    /// <summary>
    /// true면 전투에서 플레이어(owner 0)가 아닌 진영을 적 AI가 자동으로 조작한다.
    /// false면 양 진영을 직접 조작한다(핫시트). 로비의 "적 AI" 버튼으로 바꾼다.
    /// </summary>
    public static bool EnemyAiEnabled = true;

    /// <summary>
    /// 한 판에 쓸 수 있는 되감기 횟수. 0 = 끔, N = N회, <see cref="SrpRewindBudget.Unlimited"/>(음수) = 무제한.
    /// 기본값은 무제한(기존 동작). 로비의 "되감기" 버튼으로 바꾼다. 맵마다 다르게 주지 않는 전역 값이다.
    /// </summary>
    public static int RewindLimit = SrpRewindBudget.Unlimited;

    /// <summary>
    /// 핫시트(적 AI 끔)에서 되감기 횟수를 진영별로 따로 셀지. false(기본, 추천안)면 두 진영이 횟수 하나를 같이 쓰고
    /// 누구의 행동이든 되감을 수 있다(기존 동작). true면 진영마다 <see cref="RewindLimit"/>회씩 받고 자기 진영 행동만 되감는다.
    /// 적 AI가 켜져 있으면 쓰지 않는다. 기획 미정이라 설정으로 둔다. 로비의 "핫시트" 버튼으로 바꾼다.
    /// </summary>
    public static bool RewindPerSideInHotseat = false;

    /// <summary>
    /// 이동 규칙(10차). 기본은 짧은 이동(AP 1, moveRange)/긴 이동(AP 2, moveRange × 2, 뒤에 활성화 종료), 활성화당 1회다.
    /// 기획 미정이라 설정으로 둔다. 로비의 "이동" 버튼은 방식(기존/짧게·길게)만 바꾸고, 세부 값은 실험 설정 파일(13차)에서 바꾼다.
    /// 전투를 시작할 때 복사해 전투 상태에 넣는다.
    /// </summary>
    public static SrpMoveRule MoveRule = SrpMoveRule.CreateDefault();

    /// <summary>
    /// 전장의 안개(12차). 기본은 끔이다: 안개 표시를 화면에서 확인하기 전이라 첫 버전은 끄고, 확인한 뒤 기본값을 정한다.
    /// 로비의 "안개" 버튼으로 바꾼다. 켜면 진영마다 자기 유닛의 시야(<see cref="FogSightRange"/>) 안만 보인다.
    /// </summary>
    public static bool FogEnabled = false;

    /// <summary>안개 시야 거리(체비셰프 칸 수). 모든 유닛이 같은 값을 쓴다. 기본 7(근거는 <see cref="SrpFogRule.DefaultSightRange"/>).</summary>
    public static int FogSightRange = SrpFogRule.DefaultSightRange;

    /// <summary>
    /// 핫시트(적 AI 끔)에서도 안개를 쓸지. 기본 false: 한 화면을 두 사람이 보므로 차례를 넘길 때 화면을 가리지 않으면 의미가 없다.
    /// true면 지금 행동하는 진영의 시야로 그린다(화면 가리기는 하지 않는다).
    /// </summary>
    public static bool FogInHotseat = false;

    /// <summary>이번 전투에 쓸 안개 설정. 안개가 꺼져 있거나 핫시트인데 <see cref="FogInHotseat"/>가 꺼져 있으면 끈 규칙이다.</summary>
    public static SrpFogRule BuildFogRule()
    {
        bool enabled = FogEnabled && (EnemyAiEnabled || FogInHotseat);
        return new SrpFogRule { enabled = enabled, sightRange = FogSightRange };
    }

    /// <summary>
    /// 적 AI 판단 기준(13차, 위험 회피). 기본값은 11차 상수와 같다. 로비 버튼은 없고 실험 설정 파일로만 바꾼다.
    /// 전투를 시작할 때 복사해 전투 상태에 넣는다.
    /// </summary>
    public static SrpAiTuning AiTuning = SrpAiTuning.CreateDefault();

    /// <summary>
    /// 전투 반응 규칙(패링·회피·측후면 보너스 켜기/끄기, 회피 기준 성공률). 기본값은 기존 동작과 같다.
    /// 로비 버튼은 없고 실험 설정 파일(combat 묶음)로만 바꾼다. 전투를 시작할 때 복사해 전투 상태에 넣는다.
    /// </summary>
    public static SrpCombatTuning CombatTuning = SrpCombatTuning.CreateDefault();

    /// <summary>마지막으로 읽은 실험 설정 파일 결과(경로, 경고, 오류). 아직 읽지 않았으면 null.</summary>
    public static SrpExperimentSettingsLoadResult ExperimentSettingsLoad = null;

    /// <summary>
    /// 실험 설정 파일(srpg-settings.json)을 아직 읽지 않았으면 읽어 시작값으로 넣는다. 로비에 들어올 때(앱 시작) 한 번 부른다.
    /// 로비로 돌아와도 다시 읽지 않아 로비 버튼으로 바꾼 값이 유지된다.
    /// 전투 씬은 부르지 않는다: PlayMode 테스트가 설정을 바꾼 뒤 전투를 만드는데, 그때 파일을 읽으면 테스트 값과 개발자 PC의 파일이 섞인다.
    /// 그래서 전투 씬을 바로 실행하면 파일 값이 아니라 코드 기본값으로 돈다.
    /// </summary>
    public static void EnsureExperimentSettingsLoaded()
    {
        if (ExperimentSettingsLoad == null)
            ReloadExperimentSettings();
    }

    /// <summary>실험 설정 파일을 다시 읽어 시작값으로 넣는다(로비의 "설정 다시 읽기"). 로비 버튼으로 바꾼 값은 파일 값으로 돌아간다.</summary>
    public static SrpExperimentSettingsLoadResult ReloadExperimentSettings()
    {
        var result = SrpExperimentSettingsFile.Load();
        ApplyExperimentSettings(result.settings);
        ExperimentSettingsLoad = result;
        LogExperimentSettings(result);
        return result;
    }

    /// <summary>실험 설정 값을 지금 설정(로비 버튼이 바꾸는 값 포함)에 넣는다.</summary>
    public static void ApplyExperimentSettings(SrpExperimentSettings settings)
    {
        var s = settings ?? SrpExperimentSettings.CreateDefault();
        EnemyAiEnabled = s.enemyAiEnabled;
        RewindLimit = SrpRewindBudget.Normalize(s.rewindLimit);
        RewindPerSideInHotseat = s.rewindPerSideInHotseat;
        MoveRule = s.moveRule != null ? s.moveRule.Clone() : SrpMoveRule.CreateDefault();
        FogEnabled = s.fogEnabled;
        FogSightRange = s.fogSightRange;
        FogInHotseat = s.fogInHotseat;
        AiTuning = s.aiTuning != null ? s.aiTuning.Clone() : SrpAiTuning.CreateDefault();
        CombatTuning = s.combatTuning != null ? s.combatTuning.Clone() : SrpCombatTuning.CreateDefault();
    }

    /// <summary>지금 설정(로비 버튼으로 바꾼 값 포함)을 실험 설정 묶음으로 읽는다. 로비 요약 표시에 쓴다.</summary>
    public static SrpExperimentSettings CaptureExperimentSettings()
    {
        return new SrpExperimentSettings
        {
            enemyAiEnabled = EnemyAiEnabled,
            rewindLimit = RewindLimit,
            rewindPerSideInHotseat = RewindPerSideInHotseat,
            moveRule = MoveRule != null ? MoveRule.Clone() : SrpMoveRule.CreateDefault(),
            fogEnabled = FogEnabled,
            fogSightRange = FogSightRange,
            fogInHotseat = FogInHotseat,
            aiTuning = AiTuning != null ? AiTuning.Clone() : SrpAiTuning.CreateDefault(),
            combatTuning = CombatTuning != null ? CombatTuning.Clone() : SrpCombatTuning.CreateDefault(),
        };
    }

    static void LogExperimentSettings(SrpExperimentSettingsLoadResult result)
    {
        string where = result.path ?? "(파일 없음)";
        string action = result.templateCreated ? "기본값 템플릿을 새로 씀" : "읽음";
        Debug.Log($"[SRPG][Settings] 실험 설정 {action}: {where}\n{result.settings.DescribeRules()}\n{result.settings.DescribeAi()}");
        if (result.HasError)
            Debug.LogWarning($"[SRPG][Settings] {result.error}");
        foreach (string warning in result.warnings)
            Debug.LogWarning($"[SRPG][Settings] {warning}");
    }

    /// <summary>
    /// 전투 난수(회피 판정) 시드. null이면 전투를 시작할 때마다 시각 기반 시드를 쓴다.
    /// 테스트처럼 결과를 재현해야 할 때만 값을 넣는다.
    /// </summary>
    public static int? BattleRandomSeed = null;

    public const string LobbyScene      = "SrpgLobby";
    public const string BattleScene     = "SrpgBattle";
    public const string SkillMakerScene = "SrpgSkillMaker";
    public const string UnitMakerScene  = "SrpgUnitMaker";
    public const string MapMakerScene   = "SrpgMapMaker";

    /// <summary>내장 프리셋으로 전투 씬 전환.</summary>
    public static void StartBattle(SrpMapPreset preset)
    {
        SelectedPreset = preset;
        HasSelectedPreset = true;
        CustomMap      = null;
        SceneManager.LoadScene(BattleScene);
    }

    /// <summary>로드한 JSON 맵으로 전투 씬 전환.</summary>
    public static void StartBattleWithMap(SrpMapFileV1 map)
    {
        CustomMap = map;
        HasSelectedPreset = false;
        SceneManager.LoadScene(BattleScene);
    }

    /// <summary>로비 씬으로 돌아간다.</summary>
    public static void ReturnToLobby()
    {
        CustomMap = null;
        HasSelectedPreset = false;
        SelectedPreset = SrpMapPreset.M1OpeningPrototype;
        SceneManager.LoadScene(LobbyScene);
    }
}
