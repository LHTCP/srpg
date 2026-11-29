using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

/// <summary>
/// SRPG 로비 씬 — 맵 선택 후 전투 씬을 로드한다.
/// 빈 GameObject에 이 컴포넌트를 추가하면 UI를 코드로 생성한다.
/// </summary>
public class SrpLobbyController : MonoBehaviour
{
    // ── 인스펙터 ───────────────────────────────────────────────────────────────

    // 흰 글자와 명도 대비 4.5:1 이상이 되도록 어둡게 잡는다(이전 0.25/0.60/0.30은 약 3.9:1).
    [Tooltip("선택됐을 때 프리셋 버튼 강조 색상.")]
    public Color selectedColor   = new Color(0.16f, 0.42f, 0.20f, 0.95f);

    [Tooltip("미선택 프리셋 버튼 기본 색상.")]
    public Color unselectedColor = new Color(0.22f, 0.33f, 0.50f, 0.90f);

    // ── 상태 ──────────────────────────────────────────────────────────────────

    SrpMapPreset   _selectedPreset = SrpMapPreset.M1OpeningPrototype;
    SrpMapFileV1   _loadedMap;

    Button[]  _presetButtons;
    Image[]   _presetImages;
    TextMeshProUGUI _txtLoadStatus;
    TMP_Dropdown    _ddMapSelect;
    Button          _btnEnemyAi;
    Button          _btnRewindLimit;
    Button          _btnRewindPerSide;
    Button          _btnMoveMode;
    Button          _btnFog;
    TextMeshProUGUI _txtSettings;
    // 프리셋 버튼 한 줄에 놓는 개수. 6개를 한 줄에 두면 버튼 폭이 약 84px라
    // "프로토타입" 같은 라벨이 글자 단위로 세 줄 이상 꺾여 버튼 밖으로 넘친다.
    const int PresetsPerRow = 3;

    static readonly SrpMapPreset[] PresetValues =
    {
        SrpMapPreset.M1OpeningPrototype,
        SrpMapPreset.M1QaIntegrated,
        SrpMapPreset.M1EngagementLab,
        SrpMapPreset.M1ObjectiveLab,
        SrpMapPreset.M1BarricadeAssault,
        SrpMapPreset.M1ConditionLab,
    };
    static readonly string[] PresetLabels =
    {
        "첫 전투\n프로토타입",
        "M1 QA\n통합 검증",
        "교전/포위\n검증 랩",
        "승리 조건\n검증 랩",
        "방벽선\n돌파",
        "추가 조건\n검증 랩",
    };

    // ── 생명주기 ──────────────────────────────────────────────────────────────

    void Awake()
    {
        EnsureEventSystem();
        SrpFontWarmup.Warmup();
        // 실험 설정 파일(13차)을 앱 시작 때 한 번 읽어 아래 버튼들의 시작값으로 쓴다. 로비로 돌아올 때는 다시 읽지 않는다.
        SrpGameSettings.EnsureExperimentSettingsLoaded();
        BuildUi();
        RefreshMapDropdown();
        RefreshPresetButtons();
    }

    static void EnsureEventSystem()
    {
        if (FindObjectOfType<EventSystem>() == null)
        {
            var go = new GameObject("EventSystem");
            go.AddComponent<EventSystem>();
            go.AddComponent<StandaloneInputModule>();
        }
    }

    // ── UI 생성 ───────────────────────────────────────────────────────────────

    void BuildUi()
    {
        // Canvas
        var canvasGo = new GameObject("LobbyCanvas");
        var canvas   = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;

        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode        = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode    = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        canvasGo.AddComponent<GraphicRaycaster>();

        // 전체 배경
        var bg = MakePanel(canvasGo.transform, "Background", Vector2.zero, Vector2.one);
        bg.color = new Color(0.05f, 0.06f, 0.09f, 1f);

        // 중앙 콘텐츠 패널
        var centerGo = new GameObject("CenterPanel", typeof(RectTransform));
        centerGo.transform.SetParent(canvasGo.transform, false);
        var crt = centerGo.GetComponent<RectTransform>();
        crt.anchorMin = new Vector2(0.5f, 0.5f);
        crt.anchorMax = new Vector2(0.5f, 0.5f);
        crt.pivot     = new Vector2(0.5f, 0.5f);
        crt.sizeDelta = new Vector2(640f, 980f);

        centerGo.AddComponent<Image>().color = new Color(0.08f, 0.10f, 0.14f, 0.92f);

        // 패널 높이를 내용에 맞춘다. 고정 820px이면 아래쪽 메이커 버튼이 패널 배경 밖으로 넘친다.
        var fitter = centerGo.AddComponent<ContentSizeFitter>();
        fitter.verticalFit   = ContentSizeFitter.FitMode.PreferredSize;
        fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;

        var vlg = centerGo.AddComponent<VerticalLayoutGroup>();
        // 항목이 19개라 여백 36/간격 16이면 내용 높이가 약 1118px로 기준 해상도 1080을 넘는다.
        // 여백 28/간격 12로 줄여 약 1030px에 맞춘다. 항목을 더 넣으면 이 합계를 다시 확인한다.
        vlg.padding             = new RectOffset(28, 28, 28, 28);
        vlg.spacing             = 12f;
        vlg.childControlHeight  = true;
        vlg.childControlWidth   = true;
        vlg.childForceExpandHeight = false;
        vlg.childForceExpandWidth  = true;

        // 타이틀
        MakeLabel(centerGo.transform, "SRPG 프로토타입", 40, new Color(1f, 0.92f, 0.45f), 60);
        MakeLabel(centerGo.transform, "전투 시작 전 맵을 선택하세요", 22, new Color(0.7f, 0.8f, 0.9f), 36);
        MakeSeparator(centerGo.transform);

        // 맵 선택 헤더
        MakeLabel(centerGo.transform, "맵 선택", 24, new Color(0.85f, 0.95f, 1f), 32);

        // 프리셋 버튼 행 (한 줄에 PresetsPerRow개)
        _presetButtons = new Button[PresetValues.Length];
        _presetImages  = new Image[PresetValues.Length];

        GameObject presetRow = null;
        for (int i = 0; i < PresetValues.Length; i++)
        {
            if (i % PresetsPerRow == 0)
                presetRow = MakeHorizontalRow(centerGo.transform, 64);
            int captured = i;
            var btn = MakeButtonInRow(presetRow.transform, PresetLabels[i], () => OnSelectPreset(captured), PresetValues[i]);
            _presetButtons[i] = btn;
            _presetImages[i]  = btn.GetComponent<Image>();
        }

        MakeSeparator(centerGo.transform);

        // JSON 로드 섹션
        MakeLabel(centerGo.transform, "JSON 맵 로드 (선택사항)", 22, new Color(0.75f, 0.85f, 0.95f), 30);

        _ddMapSelect = MakeDropdown(centerGo.transform, new string[]{ "(맵 없음)" }, 56);
        var jsonRow = MakeHorizontalRow(centerGo.transform, 48);
        MakeSmallButton(jsonRow.transform, "불러오기", OnLoadJson, 140f);

        _txtLoadStatus = MakeLabel(centerGo.transform, "", 22, new Color(0.7f, 1f, 0.7f), 28);

        MakeSeparator(centerGo.transform);

        // 전투 설정 줄. 패널 높이를 늘리지 않도록 버튼을 한 줄에 둔다.
        var battleOptionRow = MakeHorizontalRow(centerGo.transform, 44);
        // 적 AI 켜기/끄기. 끄면 양 진영을 직접 조작한다(핫시트).
        _btnEnemyAi = MakeButton(battleOptionRow.transform, "", OnToggleEnemyAi, 44, 20);
        RefreshEnemyAiButton();
        // 되감기 횟수 한도. 끔 → 3 → 5 → 10 → 무제한 순으로 바꾼다(기본 무제한).
        _btnRewindLimit = MakeButton(battleOptionRow.transform, "", OnCycleRewindLimit, 44, 20);
        RefreshRewindLimitButton();
        // 핫시트(적 AI 끔)의 되감기 횟수: 공유(기본) / 진영별.
        _btnRewindPerSide = MakeButton(battleOptionRow.transform, "", OnToggleRewindPerSide, 44, 20);
        RefreshRewindPerSideButton();
        // 이동 방식: 짧게/길게(기본) / 기존. 세부 값(횟수, 배수, 긴 이동 뒤 종료)은 실험 설정 파일(srpg-settings.json)에서 바꾼다.
        _btnMoveMode = MakeButton(battleOptionRow.transform, "", OnToggleMoveMode, 44, 20);
        RefreshMoveModeButton();
        // 전장의 안개: 끔(기본) / 켬. 시야 거리와 핫시트 적용은 실험 설정 파일에서 바꾼다.
        _btnFog = MakeButton(battleOptionRow.transform, "", OnToggleFog, 44, 20);
        RefreshFogButton();

        // 실험 설정(13차): 지금 적용 중인 값 요약, 설정 파일 경로, 경고 개수. 화면 미확인.
        _txtSettings = MakeLabel(centerGo.transform, "", 15, new Color(0.75f, 0.82f, 0.9f), 84);
        _txtSettings.textWrappingMode = TextWrappingModes.Normal;
        MakeButton(centerGo.transform, "설정 다시 읽기 (srpg-settings.json)", OnReloadSettings, 40, 18);
        RefreshSettingsSummary();

        // 전투 시작 버튼
        MakeButton(centerGo.transform, "전투 시작", OnStartBattle, 72, 30);

        MakeSeparator(centerGo.transform);

        // 메이커 섹션
        MakeLabel(centerGo.transform, "데이터 관리", 24, new Color(0.85f, 0.95f, 1f), 32);
        var makerRow = MakeHorizontalRow(centerGo.transform, 60);
        MakeMakerButton(makerRow.transform, "스킬 메이커",
            () => UnityEngine.SceneManagement.SceneManager.LoadScene(SrpGameSettings.SkillMakerScene));
        MakeMakerButton(makerRow.transform, "유닛 메이커",
            () => UnityEngine.SceneManagement.SceneManager.LoadScene(SrpGameSettings.UnitMakerScene));
        MakeMakerButton(makerRow.transform, "맵 메이커",
            () => UnityEngine.SceneManagement.SceneManager.LoadScene(SrpGameSettings.MapMakerScene));
    }

    // ── 버튼 핸들러 ───────────────────────────────────────────────────────────

    void OnSelectPreset(int index)
    {
        _selectedPreset = PresetValues[Mathf.Clamp(index, 0, PresetValues.Length - 1)];
        _loadedMap      = null;
        _txtLoadStatus.text = "";
        RefreshPresetButtons();
    }

    void OnLoadJson()
    {
        if (_ddMapSelect == null || _ddMapSelect.options.Count == 0)
        {
            _txtLoadStatus.text = "불러올 맵이 없습니다.";
            _txtLoadStatus.color = new Color(1f, 0.6f, 0.4f);
            return;
        }
        string fileName = _ddMapSelect.options[_ddMapSelect.value].text;
        if (fileName == "(맵 없음)" || string.IsNullOrEmpty(fileName))
        {
            _txtLoadStatus.text = "맵을 선택하세요.";
            _txtLoadStatus.color = new Color(1f, 0.6f, 0.4f);
            return;
        }
        if (SrpMapIO.TryLoad(fileName, out var map))
        {
            _loadedMap = map;
            _txtLoadStatus.text  = $"로드 완료: {map.name} ({map.width}×{map.height})";
            _txtLoadStatus.color = new Color(0.5f, 1f, 0.5f);
            foreach (var img in _presetImages)
                img.color = unselectedColor;
        }
        else
        {
            _loadedMap = null;
            _txtLoadStatus.text  = $"'{fileName}.json' 파일을 찾을 수 없습니다.";
            _txtLoadStatus.color = new Color(1f, 0.5f, 0.4f);
        }
    }

    void OnToggleEnemyAi()
    {
        SrpGameSettings.EnemyAiEnabled = !SrpGameSettings.EnemyAiEnabled;
        RefreshEnemyAiButton();
        RefreshSettingsSummary();
    }

    void RefreshEnemyAiButton()
    {
        if (_btnEnemyAi == null)
            return;
        var label = _btnEnemyAi.GetComponentInChildren<TextMeshProUGUI>();
        if (label != null)
            label.text = SrpGameSettings.EnemyAiEnabled
                ? "적 AI: 켬"
                : "적 AI: 끔 (핫시트)";
        _btnEnemyAi.GetComponent<Image>().color = SrpGameSettings.EnemyAiEnabled
            ? new Color(0.18f, 0.50f, 0.22f, 0.95f)
            : new Color(0.28f, 0.38f, 0.55f, 0.9f);
    }

    void OnCycleRewindLimit()
    {
        SrpGameSettings.RewindLimit = SrpRewindBudget.NextLobbyLimit(SrpGameSettings.RewindLimit);
        RefreshRewindLimitButton();
        RefreshSettingsSummary();
    }

    void RefreshRewindLimitButton()
    {
        if (_btnRewindLimit == null)
            return;
        var label = _btnRewindLimit.GetComponentInChildren<TextMeshProUGUI>();
        if (label != null)
            label.text = $"되감기: {SrpRewindBudget.DescribeLimit(SrpGameSettings.RewindLimit)}";
        _btnRewindLimit.GetComponent<Image>().color = SrpGameSettings.RewindLimit == 0
            ? new Color(0.45f, 0.25f, 0.22f, 0.9f)
            : new Color(0.28f, 0.38f, 0.55f, 0.9f);
    }

    void OnToggleRewindPerSide()
    {
        SrpGameSettings.RewindPerSideInHotseat = !SrpGameSettings.RewindPerSideInHotseat;
        RefreshRewindPerSideButton();
        RefreshSettingsSummary();
    }

    void RefreshRewindPerSideButton()
    {
        if (_btnRewindPerSide == null)
            return;
        var label = _btnRewindPerSide.GetComponentInChildren<TextMeshProUGUI>();
        if (label != null)
            label.text = SrpGameSettings.RewindPerSideInHotseat
                ? "핫시트: 진영별"
                : "핫시트: 공유";
        _btnRewindPerSide.GetComponent<Image>().color = new Color(0.28f, 0.38f, 0.55f, 0.9f);
    }

    void OnToggleMoveMode()
    {
        if (SrpGameSettings.MoveRule == null)
            SrpGameSettings.MoveRule = SrpMoveRule.CreateDefault();
        SrpGameSettings.MoveRule.mode = SrpGameSettings.MoveRule.IsLegacy
            ? SrpMoveMode.ShortLong
            : SrpMoveMode.Legacy;
        RefreshMoveModeButton();
        RefreshSettingsSummary();
    }

    void RefreshMoveModeButton()
    {
        if (_btnMoveMode == null)
            return;
        bool legacy = SrpGameSettings.MoveRule != null && SrpGameSettings.MoveRule.IsLegacy;
        var label = _btnMoveMode.GetComponentInChildren<TextMeshProUGUI>();
        if (label != null)
            label.text = legacy ? "이동: 기존" : "이동: 짧게/길게";
        _btnMoveMode.GetComponent<Image>().color = new Color(0.28f, 0.38f, 0.55f, 0.9f);
    }

    void OnToggleFog()
    {
        SrpGameSettings.FogEnabled = !SrpGameSettings.FogEnabled;
        RefreshFogButton();
        RefreshSettingsSummary();
    }

    void RefreshFogButton()
    {
        if (_btnFog == null)
            return;
        var label = _btnFog.GetComponentInChildren<TextMeshProUGUI>();
        if (label != null)
            label.text = SrpGameSettings.FogEnabled ? "안개: 켬" : "안개: 끔";
        _btnFog.GetComponent<Image>().color = SrpGameSettings.FogEnabled
            ? new Color(0.36f, 0.30f, 0.55f, 0.9f)
            : new Color(0.28f, 0.38f, 0.55f, 0.9f);
    }

    /// <summary>설정 파일을 다시 읽는다. 로비 버튼으로 바꾼 값은 파일 값으로 돌아간다.</summary>
    void OnReloadSettings()
    {
        SrpGameSettings.ReloadExperimentSettings();
        RefreshEnemyAiButton();
        RefreshRewindLimitButton();
        RefreshRewindPerSideButton();
        RefreshMoveModeButton();
        RefreshFogButton();
        RefreshSettingsSummary();
    }

    /// <summary>지금 적용 중인 값(로비 버튼 포함) 두 줄과 설정 파일 경로·경고 한 줄을 보여 준다.</summary>
    void RefreshSettingsSummary()
    {
        if (_txtSettings == null)
            return;
        var current = SrpGameSettings.CaptureExperimentSettings();
        var load = SrpGameSettings.ExperimentSettingsLoad;
        string fileLine;
        bool problem = false;
        if (load == null)
        {
            fileLine = "설정 파일: 읽지 않음(코드 기본값)";
        }
        else
        {
            string path = load.path ?? "(쓰지 못함)";
            string created = load.templateCreated ? " (기본값으로 새로 만듦)" : "";
            fileLine = $"설정 파일: {path}{created}";
            if (load.HasError)
            {
                fileLine += $"\n<color=#FF9A80>{load.error}</color>";
                problem = true;
            }
            else if (load.warnings.Count > 0)
            {
                fileLine += $"\n<color=#FFD080>경고 {load.warnings.Count}개: {load.warnings[0]}</color>";
                problem = true;
            }
        }
        _txtSettings.text = $"{current.DescribeRules()}\n{current.DescribeAi()}\n<size=13>{fileLine}</size>";
        _txtSettings.color = problem ? new Color(0.9f, 0.85f, 0.75f) : new Color(0.75f, 0.82f, 0.9f);
    }

    void OnStartBattle()
    {
        if (_loadedMap != null)
            SrpGameSettings.StartBattleWithMap(_loadedMap);
        else
            SrpGameSettings.StartBattle(_selectedPreset);
    }

    void RefreshPresetButtons()
    {
        for (int i = 0; i < _presetImages.Length; i++)
            _presetImages[i].color = (PresetValues[i] == _selectedPreset && _loadedMap == null)
                ? selectedColor
                : unselectedColor;
    }

    void RefreshMapDropdown()
    {
        if (_ddMapSelect == null) return;
        string[] maps = SrpMapIO.ListMaps();
        string[] options = maps.Length > 0 ? maps : new[] { "(맵 없음)" };
        SetDropdownOptions(_ddMapSelect, options);
        _ddMapSelect.value = 0;
        _ddMapSelect.RefreshShownValue();
    }

    // ── UI 헬퍼 ───────────────────────────────────────────────────────────────

    static Image MakePanel(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin  = anchorMin;
        rt.anchorMax  = anchorMax;
        rt.offsetMin  = Vector2.zero;
        rt.offsetMax  = Vector2.zero;
        return go.AddComponent<Image>();
    }

    static TextMeshProUGUI MakeLabel(Transform parent, string text, int fontSize, Color color, float minH)
    {
        var go = new GameObject("Lbl", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        go.AddComponent<LayoutElement>().minHeight = minH;
        var t = go.AddComponent<TextMeshProUGUI>();
        t.fontSize  = fontSize;
        t.color     = color;
        t.alignment = TextAlignmentOptions.Center;
        t.overflowMode = TextOverflowModes.Overflow;
        t.text      = text;
        return t;
    }

    static void MakeSeparator(Transform parent)
    {
        var go = new GameObject("Sep", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        go.AddComponent<LayoutElement>().minHeight = 2;
        go.AddComponent<Image>().color = new Color(1f, 1f, 1f, 0.14f);
    }

    static GameObject MakeHorizontalRow(Transform parent, float height)
    {
        var go = new GameObject("Row", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var le = go.AddComponent<LayoutElement>();
        le.minHeight       = height;
        le.preferredHeight = height;
        var hlg = go.AddComponent<HorizontalLayoutGroup>();
        hlg.spacing             = 12f;
        hlg.childControlHeight  = true;
        hlg.childControlWidth   = true;
        hlg.childForceExpandHeight = true;
        hlg.childForceExpandWidth  = true;
        return go;
    }

    Button MakeButtonInRow(Transform parent, string label, UnityEngine.Events.UnityAction onClick,
        SrpMapPreset preset)
    {
        var go  = new GameObject("BtnPreset_" + preset, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        go.AddComponent<Image>().color = unselectedColor;
        var b   = go.AddComponent<Button>();
        b.onClick.AddListener(onClick);

        var textGo = new GameObject("Label", typeof(RectTransform));
        textGo.transform.SetParent(go.transform, false);
        var trt = textGo.GetComponent<RectTransform>();
        trt.anchorMin = Vector2.zero;
        trt.anchorMax = Vector2.one;
        trt.offsetMin = trt.offsetMax = Vector2.zero;
        var tx = textGo.AddComponent<TextMeshProUGUI>();
        tx.fontSize  = 22;
        tx.color     = Color.white;
        tx.alignment = TextAlignmentOptions.Center;
        tx.margin    = new Vector4(6f, 2f, 6f, 2f);
        tx.text      = label;
        return b;
    }

    static Button MakeButton(Transform parent, string label,
        UnityEngine.Events.UnityAction onClick, float height, int fontSize = 24)
    {
        var go = new GameObject("Btn_" + label, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var le = go.AddComponent<LayoutElement>();
        le.minHeight       = height;
        le.preferredHeight = height;
        le.flexibleWidth   = 1;
        go.AddComponent<Image>().color = new Color(0.18f, 0.50f, 0.22f, 0.95f);
        var b = go.AddComponent<Button>();
        b.onClick.AddListener(onClick);

        var textGo = new GameObject("Label", typeof(RectTransform));
        textGo.transform.SetParent(go.transform, false);
        var trt = textGo.GetComponent<RectTransform>();
        trt.anchorMin = Vector2.zero;
        trt.anchorMax = Vector2.one;
        trt.offsetMin = trt.offsetMax = Vector2.zero;
        var tx = textGo.AddComponent<TextMeshProUGUI>();
        tx.fontSize  = fontSize;
        tx.color     = Color.white;
        tx.alignment = TextAlignmentOptions.Center;
        tx.text      = label;
        return b;
    }

    static void MakeSmallButton(Transform parent, string label,
        UnityEngine.Events.UnityAction onClick, float width)
    {
        var go = new GameObject("Btn_" + label, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var le = go.AddComponent<LayoutElement>();
        le.minWidth       = width;
        le.preferredWidth = width;
        le.flexibleWidth  = 0;
        go.AddComponent<Image>().color = new Color(0.28f, 0.38f, 0.55f, 0.9f);
        var b = go.AddComponent<Button>();
        b.onClick.AddListener(onClick);

        var textGo = new GameObject("Label", typeof(RectTransform));
        textGo.transform.SetParent(go.transform, false);
        var trt = textGo.GetComponent<RectTransform>();
        trt.anchorMin = Vector2.zero;
        trt.anchorMax = Vector2.one;
        trt.offsetMin = trt.offsetMax = Vector2.zero;
        var tx = textGo.AddComponent<TextMeshProUGUI>();
        tx.fontSize  = 22;
        tx.color     = Color.white;
        tx.alignment = TextAlignmentOptions.Center;
        tx.text      = label;
    }

    TMP_Dropdown MakeDropdown(Transform parent, string[] options, float height)
    {
        var go = new GameObject("Dropdown", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var le = go.AddComponent<LayoutElement>();
        le.minHeight = height;
        le.preferredHeight = height;
        le.flexibleWidth = 1;
        go.AddComponent<Image>().color = new Color(0.12f, 0.14f, 0.18f, 0.95f);
        var dd = go.AddComponent<TMP_Dropdown>();

        // Caption text
        var captionGo = new GameObject("Label", typeof(RectTransform));
        captionGo.transform.SetParent(go.transform, false);
        var crt = captionGo.GetComponent<RectTransform>();
        crt.anchorMin = new Vector2(0f, 0f);
        crt.anchorMax = new Vector2(1f, 1f);
        crt.offsetMin = new Vector2(8f, 0f);
        crt.offsetMax = new Vector2(-8f, 0f);
        var captionTx = captionGo.AddComponent<TextMeshProUGUI>();
        captionTx.fontSize = 22;
        captionTx.color = Color.white;
        captionTx.alignment = TextAlignmentOptions.Left;
        dd.captionText = captionTx;

        // Template
        var templateGo = new GameObject("Template", typeof(RectTransform));
        templateGo.transform.SetParent(go.transform, false);
        templateGo.SetActive(false);
        var trt = templateGo.GetComponent<RectTransform>();
        trt.anchorMin = new Vector2(0f, 0f);
        trt.anchorMax = new Vector2(1f, 0f);
        trt.pivot     = new Vector2(0.5f, 1f);
        trt.sizeDelta = new Vector2(0f, 150f);
        templateGo.AddComponent<Image>().color = new Color(0.12f, 0.14f, 0.18f, 0.95f);
        var scrollRect = templateGo.AddComponent<ScrollRect>();
        dd.template = trt;

        // Viewport
        var viewportGo = new GameObject("Viewport", typeof(RectTransform));
        viewportGo.transform.SetParent(templateGo.transform, false);
        var vrt = viewportGo.GetComponent<RectTransform>();
        vrt.anchorMin = Vector2.zero;
        vrt.anchorMax = Vector2.one;
        vrt.offsetMin = vrt.offsetMax = Vector2.zero;
        viewportGo.AddComponent<RectMask2D>();
        scrollRect.viewport = vrt;

        // Content
        var contentGo = new GameObject("Content", typeof(RectTransform));
        contentGo.transform.SetParent(viewportGo.transform, false);
        var contentRt = contentGo.GetComponent<RectTransform>();
        contentRt.anchorMin = new Vector2(0f, 1f);
        contentRt.anchorMax = new Vector2(1f, 1f);
        contentRt.pivot     = new Vector2(0.5f, 1f);
        contentRt.sizeDelta = new Vector2(0f, 28f);
        scrollRect.content = contentRt;

        // Item
        var itemGo = new GameObject("Item", typeof(RectTransform));
        itemGo.transform.SetParent(contentGo.transform, false);
        var irt = itemGo.GetComponent<RectTransform>();
        irt.anchorMin = new Vector2(0f, 0.5f);
        irt.anchorMax = new Vector2(1f, 0.5f);
        irt.sizeDelta = new Vector2(0f, 28f);
        itemGo.AddComponent<Image>().color = new Color(0.18f, 0.22f, 0.30f);
        var toggle = itemGo.AddComponent<Toggle>();
        dd.itemText = null;

        var itemLabelGo = new GameObject("Item Label", typeof(RectTransform));
        itemLabelGo.transform.SetParent(itemGo.transform, false);
        var ilrt = itemLabelGo.GetComponent<RectTransform>();
        ilrt.anchorMin = Vector2.zero;
        ilrt.anchorMax = Vector2.one;
        ilrt.offsetMin = new Vector2(8f, 0f);
        ilrt.offsetMax = Vector2.zero;
        var itemLabelTx = itemLabelGo.AddComponent<TextMeshProUGUI>();
        itemLabelTx.fontSize = 20;
        itemLabelTx.color = Color.white;
        itemLabelTx.alignment = TextAlignmentOptions.Left;
        dd.itemText = itemLabelTx;
        toggle.graphic = itemGo.GetComponent<Image>();
        dd.itemImage = null;

        SetDropdownOptions(dd, options);
        return dd;
    }

    static void SetDropdownOptions(TMP_Dropdown dd, string[] options)
    {
        dd.ClearOptions();
        var list = new System.Collections.Generic.List<TMP_Dropdown.OptionData>();
        foreach (var o in options)
            list.Add(new TMP_Dropdown.OptionData(o));
        dd.AddOptions(list);
    }

    static TMP_InputField MakeInputField(Transform parent, string placeholder)
    {
        var go = new GameObject("InputField", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        go.AddComponent<Image>().color = new Color(0.12f, 0.14f, 0.18f, 0.95f);
        var field = go.AddComponent<TMP_InputField>();

        // Text Area (viewport — TMP_InputField 필수 구조)
        var areaGo = new GameObject("Text Area", typeof(RectTransform));
        areaGo.transform.SetParent(go.transform, false);
        FillRect(areaGo.GetComponent<RectTransform>(), 6);
        areaGo.AddComponent<RectMask2D>();
        field.textViewport = areaGo.GetComponent<RectTransform>();

        // Placeholder
        var phGo = new GameObject("Placeholder", typeof(RectTransform));
        phGo.transform.SetParent(areaGo.transform, false);
        FillRect(phGo.GetComponent<RectTransform>(), 0);
        var phTx = phGo.AddComponent<TextMeshProUGUI>();
        phTx.fontSize  = 20;
        phTx.color     = new Color(0.5f, 0.5f, 0.55f);
        phTx.fontStyle = FontStyles.Italic;
        phTx.text      = placeholder;
        field.placeholder = phTx;

        // Text
        var txGo = new GameObject("Text", typeof(RectTransform));
        txGo.transform.SetParent(areaGo.transform, false);
        FillRect(txGo.GetComponent<RectTransform>(), 0);
        var inputTx = txGo.AddComponent<TextMeshProUGUI>();
        inputTx.fontSize = 20;
        inputTx.color    = Color.white;
        field.textComponent = inputTx;

        return field;
    }

    static void MakeMakerButton(Transform parent, string label,
        UnityEngine.Events.UnityAction onClick)
    {
        var go = new GameObject("Btn_" + label, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        go.AddComponent<Image>().color = new Color(0.28f, 0.38f, 0.55f, 0.92f);
        var b = go.AddComponent<Button>();
        b.onClick.AddListener(onClick);

        var textGo = new GameObject("Label", typeof(RectTransform));
        textGo.transform.SetParent(go.transform, false);
        var trt = textGo.GetComponent<RectTransform>();
        trt.anchorMin = Vector2.zero;
        trt.anchorMax = Vector2.one;
        trt.offsetMin = trt.offsetMax = Vector2.zero;
        var tx = textGo.AddComponent<TextMeshProUGUI>();
        tx.fontSize = 22;
        tx.color = Color.white;
        tx.alignment = TextAlignmentOptions.Center;
        tx.text = label;
    }

    static void FillRect(RectTransform rt, float padding)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(padding, padding);
        rt.offsetMax = new Vector2(-padding, -padding);
    }

}
