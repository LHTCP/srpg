using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 전장의 안개 표시(12차, 화면 미확인 최소 구현). 규칙과 판정은 SrpVisibility가 하고, 여기서는 보는 진영 기준으로
/// 보이지 않는 칸을 어둡게 칠하고, 보이지 않는 적 유닛과 그 피드백(링, 방향 화살표, 상태 배지, 떠오르는 글자)을 숨기며,
/// 마지막으로 본 위치에 흐린 표시를 둔다. 안개가 꺼져 있으면 아무것도 바꾸지 않는다.
/// </summary>
public partial class SrpGameController
{
    static readonly Color FogTileTint = new Color(0.04f, 0.05f, 0.08f);
    const float FogTileDarken = 0.62f;
    static readonly Color FogLastSeenColor = new Color(0.55f, 0.55f, 0.6f);

    bool[] _fogVisible;
    readonly Dictionary<int, GameObject> _fogLastSeenMarkers = new Dictionary<int, GameObject>();
    Sprite _unknownTurnOrderSprite;
    // 보이지 않는 적의 AI 행동 중에는 로그를 모았다가 한 줄로 바꾼다(null이면 모으지 않는다).
    List<string> _fogLogBuffer;

    bool IsFogActive => SrpVisibility.IsActive(_state);

    /// <summary>
    /// 화면을 그리는 진영. 적 AI가 켜져 있으면 플레이어 진영(owner 0), 핫시트에서 안개를 켰으면 지금 행동하는 진영이다.
    /// </summary>
    int FogViewerOwner()
    {
        return _enemyAiEnabled ? PlayerOwner : CurrentRewindOwner();
    }

    /// <summary>안개 때문에 보는 진영에게 숨겨야 하는 유닛인가. 안개가 꺼져 있으면 늘 false.</summary>
    bool IsHiddenFromViewer(SrpUnitRuntime unit)
    {
        if (unit == null || !IsFogActive)
            return false;
        int viewer = FogViewerOwner();
        return unit.owner != viewer && !SrpVisibility.IsUnitVisibleTo(_state, viewer, unit);
    }

    /// <summary>칸의 유닛. 보는 진영에게 숨긴 유닛이면 null(빈 칸처럼 다룬다).</summary>
    SrpUnitRuntime GetShownOccupant(int x, int y)
    {
        var occupant = _state.GetOccupant(x, y);
        return IsHiddenFromViewer(occupant) ? null : occupant;
    }

    /// <summary>
    /// 이동 위협선·스킬 예상처럼 적 정보를 보여 주는 계산에 쓸 상태. 안개가 켜져 있으면 보는 진영이 지금 보는 적만 남긴 복제본이다.
    /// </summary>
    SrpBattleState GetFogViewState(SrpBattleState source)
    {
        if (!SrpVisibility.IsActive(source))
            return source;
        return SrpVisibility.BuildKnowledgeView(source, FogViewerOwner(), includeLastSeen: false);
    }

    /// <summary>보는 진영의 가시 칸을 다시 계산하고 바닥 어둡게 칠하기와 마지막으로 본 위치 표시를 갱신한다.</summary>
    void RefreshFogView()
    {
        if (_state == null || _tileRenderers == null)
            return;
        if (!IsFogActive)
        {
            if (_fogVisible != null)
            {
                _fogVisible = null;
                RebuildAllTileColors();
            }
            ClearFogLastSeenMarkers();
            return;
        }

        int viewer = FogViewerOwner();
        _fogVisible = SrpVisibility.ComputeVisibleTiles(_state, viewer);
        RebuildAllTileColors();
        RefreshFogLastSeenMarkers(viewer);
    }

    /// <summary>바닥 색에 안개를 얹는다(RebuildTileColor가 부른다).</summary>
    Color ApplyFogToTileColor(int x, int y, Color color)
    {
        if (_fogVisible == null || !IsFogActive)
            return color;
        int index = _state.Index(x, y);
        if (index < 0 || index >= _fogVisible.Length || _fogVisible[index])
            return color;
        return Color.Lerp(color, FogTileTint, FogTileDarken);
    }

    void RefreshFogLastSeenMarkers(int viewer)
    {
        var keep = new HashSet<int>();
        foreach (var seen in _state.FogMemory.GetLastSeen(viewer))
        {
            var unit = GetUnit(seen.unitId);
            if (unit == null || unit.eliminated || !IsHiddenFromViewer(unit))
                continue;
            keep.Add(seen.unitId);
            if (!_fogLastSeenMarkers.TryGetValue(seen.unitId, out var marker) || marker == null)
            {
                marker = CreateUnitViewObject();
                marker.name = $"fog_last_seen_{seen.unitId}";
                var collider = marker.GetComponent<Collider>();
                if (collider != null)
                    collider.enabled = false;
                _fogLastSeenMarkers[seen.unitId] = marker;
            }
            marker.transform.position = new Vector3(seen.x * cellSize, 0.08f, seen.y * cellSize);
            marker.transform.rotation = Quaternion.identity;
            marker.transform.localScale = new Vector3(0.5f, 0.12f, 0.5f);
            ApplyColor(marker.GetComponent<Renderer>(), FogLastSeenColor);
        }

        var remove = new List<int>();
        foreach (var kv in _fogLastSeenMarkers)
            if (!keep.Contains(kv.Key))
                remove.Add(kv.Key);
        foreach (int id in remove)
        {
            if (_fogLastSeenMarkers[id] != null)
                Destroy(_fogLastSeenMarkers[id]);
            _fogLastSeenMarkers.Remove(id);
        }
    }

    void ClearFogLastSeenMarkers()
    {
        foreach (var kv in _fogLastSeenMarkers)
            if (kv.Value != null)
                Destroy(kv.Value);
        _fogLastSeenMarkers.Clear();
    }

    /// <summary>행동 순서 패널의 보이지 않는 적: "?" 얼굴, 마우스를 올려도 정보를 보여 주지 않는다.</summary>
    void ApplyHiddenTurnOrderIcon(TurnOrderIconEntry entry, SrpUnitRuntime unit, bool isCurrent)
    {
        ApplyTurnOrderIcon(entry, unit, isCurrent);
        entry.portrait.sprite = GetUnknownTurnOrderSprite();
        SetHoverTrigger(EnsureEventTrigger(entry.root), () => { }, () => { });
    }

    Sprite GetUnknownTurnOrderSprite()
    {
        if (_unknownTurnOrderSprite != null)
            return _unknownTurnOrderSprite;

        var tex = new Texture2D(64, 64, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        FillTexture(tex, Color.clear);
        Color face = new Color(0.42f, 0.44f, 0.5f, 1f);
        Color ink = new Color(0.035f, 0.04f, 0.055f, 1f);
        DrawDisc(tex, 32, 30, 23, face);
        DrawCircle(tex, 32, 30, 23, ink);
        // "?" 모양: 위쪽 고리, 아래로 내려오는 획, 점.
        DrawLine(tex, 24, 38, 27, 44, ink, 3);
        DrawLine(tex, 27, 44, 37, 44, ink, 3);
        DrawLine(tex, 37, 44, 40, 38, ink, 3);
        DrawLine(tex, 40, 38, 32, 30, ink, 3);
        DrawLine(tex, 32, 30, 32, 24, ink, 3);
        DrawDisc(tex, 32, 16, 3, ink);
        tex.Apply();
        _unknownTurnOrderSprite = Sprite.Create(tex, new Rect(0, 0, 64, 64), new Vector2(0.5f, 0.5f), 64f);
        return _unknownTurnOrderSprite;
    }

    /// <summary>AI 행동 하나를 실행하는 동안 로그를 모은다. 보이지 않는 적이면 끝난 뒤 한 줄로 바꾼다.</summary>
    void BeginFogLogBuffer()
    {
        _fogLogBuffer = IsFogActive ? new List<string>() : null;
    }

    void EndFogLogBuffer(bool hiddenBefore, bool hiddenAfter, SrpEnemyAiActionType type)
    {
        string summary = SrpEnemyAiAction.IsFree(type)
            ? null
            : type == SrpEnemyAiActionType.Move ? "보이지 않는 적이 움직였습니다." : "보이지 않는 적이 행동했습니다.";
        EndFogLogBuffer(hiddenBefore && hiddenAfter, summary);
    }

    /// <summary>모은 로그를 쓴다. hidden이면 모은 줄을 버리고 summary(null이면 아무것도)만 쓴다.</summary>
    void EndFogLogBuffer(bool hidden, string summary)
    {
        var buffered = _fogLogBuffer;
        _fogLogBuffer = null;
        if (buffered == null)
            return;
        if (hidden)
        {
            if (!string.IsNullOrEmpty(summary))
                LogLine(summary);
            return;
        }
        foreach (var line in buffered)
            LogLine(line);
    }

    /// <summary>LogLine이 먼저 부른다. 모으는 중이면 true를 돌려 바로 쓰지 않는다.</summary>
    bool TryBufferFogLog(string msg)
    {
        if (_fogLogBuffer == null)
            return false;
        _fogLogBuffer.Add(msg);
        return true;
    }
}
