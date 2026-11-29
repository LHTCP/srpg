using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 전장의 안개 설정(순수 데이터, 12차). 기획이 정해지지 않아 설정값으로 두고 추천안을 기본값으로 한다.
/// 전투 상태(<see cref="SrpBattleState.FogRule"/>)가 들고 있어 런타임, 되감기 스냅숏, AI 시뮬레이션이 같은 규칙을 쓴다.
/// 판정은 <see cref="SrpVisibility"/>가 한다. 근거는 SRPG_IMPLEMENTATION_DECISIONS.md "12차" 절.
/// </summary>
[System.Serializable]
public sealed class SrpFogRule
{
    /// <summary>
    /// 시야 거리 기본값(체비셰프 칸 수). 기본 맵은 가로 8~14칸, 사거리 3~5, 짧은 이동 3~5칸이다.
    /// 가장 긴 사거리(5)보다 2칸 길게 잡아, 쏠 수 있는 적은 대부분 먼저 보이고 맵 양 끝의 시작 위치끼리는 서로 보이지 않는다.
    /// </summary>
    public const int DefaultSightRange = 7;
    public const int MinSightRange = 1;
    public const int MaxSightRange = 20;

    /// <summary>안개를 켤지. 기본은 끔(화면을 확인하기 전이라 첫 버전은 끈다). 끄면 모든 판정이 안개 이전과 같다.</summary>
    public bool enabled = false;

    /// <summary>모든 유닛의 시야 거리(체비셰프). 유닛별 시야 필드는 데이터 형식 변경이라 아직 두지 않는다.</summary>
    public int sightRange = DefaultSightRange;

    public int SightRange => Mathf.Clamp(sightRange, MinSightRange, MaxSightRange);

    public static SrpFogRule CreateDefault()
    {
        return new SrpFogRule();
    }

    public static SrpFogRule CreateEnabled(int sightRange = DefaultSightRange)
    {
        return new SrpFogRule { enabled = true, sightRange = sightRange };
    }

    public SrpFogRule Clone()
    {
        return (SrpFogRule)MemberwiseClone();
    }
}

/// <summary>한 진영이 마지막으로 본 적 유닛의 위치.</summary>
public struct SrpLastSeen
{
    public int unitId;
    public int x;
    public int y;
    /// <summary>마지막으로 본 라운드.</summary>
    public int round;
}

/// <summary>
/// 진영별 안개 기억(12차). 전투 상태에 들어 있어 Clone(되감기 스냅숏, 예상 결과, AI 시뮬레이션)과 함께 복사된다.
/// 갱신은 <see cref="SrpVisibility.RefreshMemory"/>가 한다.
/// </summary>
public sealed class SrpFogMemory
{
    readonly Dictionary<int, Dictionary<int, SrpLastSeen>> _lastSeen = new Dictionary<int, Dictionary<int, SrpLastSeen>>();
    readonly Dictionary<int, Vector2Int> _startCenters = new Dictionary<int, Vector2Int>();
    // 진영별로 한 번이라도 본 칸(Index 순). 탐색이 이미 본 곳으로 되돌아가지 않게 한다.
    readonly Dictionary<int, bool[]> _seenTiles = new Dictionary<int, bool[]>();

    /// <summary>승리 조건이 가리키는 칸(항상 보이는 칸). 전투 중 바뀌지 않으므로 복제본과 같이 쓴다.</summary>
    internal bool[] alwaysVisible;

    public bool HasStartCenters => _startCenters.Count > 0;

    public bool TryGetLastSeen(int owner, int unitId, out SrpLastSeen seen)
    {
        seen = default;
        return _lastSeen.TryGetValue(owner, out var map) && map.TryGetValue(unitId, out seen);
    }

    /// <summary>owner가 기억하는 적 위치 전체(유닛 id 순).</summary>
    public List<SrpLastSeen> GetLastSeen(int owner)
    {
        var list = new List<SrpLastSeen>();
        if (_lastSeen.TryGetValue(owner, out var map))
            list.AddRange(map.Values);
        list.Sort((a, b) => a.unitId.CompareTo(b.unitId));
        return list;
    }

    public void SetLastSeen(int owner, SrpLastSeen seen)
    {
        if (!_lastSeen.TryGetValue(owner, out var map))
        {
            map = new Dictionary<int, SrpLastSeen>();
            _lastSeen[owner] = map;
        }
        map[seen.unitId] = seen;
    }

    public bool ForgetLastSeen(int owner, int unitId)
    {
        return _lastSeen.TryGetValue(owner, out var map) && map.Remove(unitId);
    }

    /// <summary>owner 진영이 이 칸(Index)을 한 번이라도 본 적이 있는가(지금 보이는지는 따로 본다).</summary>
    public bool HasSeenTile(int owner, int index)
    {
        return _seenTiles.TryGetValue(owner, out var seen) && index >= 0 && index < seen.Length && seen[index];
    }

    /// <summary>지금 보이는 칸을 본 적 있는 칸에 더한다.</summary>
    public void MarkSeen(int owner, bool[] visible)
    {
        if (visible == null)
            return;
        if (!_seenTiles.TryGetValue(owner, out var seen) || seen.Length != visible.Length)
        {
            seen = new bool[visible.Length];
            _seenTiles[owner] = seen;
        }
        for (int i = 0; i < visible.Length; i++)
            seen[i] |= visible[i];
    }

    /// <summary>진영의 시작 위치 중심(전투 시작 때 유닛 앵커 평균). 정보가 없는 AI의 탐색 목표로 쓴다.</summary>
    public bool TryGetStartCenter(int owner, out Vector2Int center)
    {
        return _startCenters.TryGetValue(owner, out center);
    }

    public void SetStartCenter(int owner, Vector2Int center)
    {
        _startCenters[owner] = center;
    }

    public SrpFogMemory Clone()
    {
        var copy = new SrpFogMemory { alwaysVisible = alwaysVisible };
        foreach (var kv in _lastSeen)
            copy._lastSeen[kv.Key] = new Dictionary<int, SrpLastSeen>(kv.Value);
        foreach (var kv in _startCenters)
            copy._startCenters[kv.Key] = kv.Value;
        foreach (var kv in _seenTiles)
            copy._seenTiles[kv.Key] = (bool[])kv.Value.Clone();
        return copy;
    }
}

/// <summary>
/// 전장의 안개 가시성 판정(순수 로직, 12차).
/// 칸은 그 진영의 살아 있는 유닛 중 하나가 시야 거리(체비셰프) 안에 있고 지형 사선(SrpLineOfSight, Terrain 규칙)이 열려 있으면 보인다.
/// 같은 진영 유닛끼리 시야를 공유한다. 승리 조건이 가리키는 칸(상호작용 목표, 도달 칸, 거점)은 항상 보인다.
/// 유닛은 차지한 칸 중 하나라도 보이면 보인다. 안개가 꺼져 있으면 모든 칸과 유닛이 보인다.
/// </summary>
public static class SrpVisibility
{
    /// <summary>시야를 막는 규칙. 유닛은 시야를 막지 않는다(사격 사선과 다르다).</summary>
    public const SrpSightRule FogSightRule = SrpSightRule.Terrain;

    public static bool IsActive(SrpBattleState state)
    {
        return state != null && state.FogRule != null && state.FogRule.enabled;
    }

    /// <summary>owner 진영이 (x, y) 칸을 보는가.</summary>
    public static bool IsTileVisibleTo(SrpBattleState state, int owner, int x, int y)
    {
        if (!IsActive(state))
            return true;
        if (!state.InBounds(x, y))
            return false;
        if (IsAlwaysVisible(state, x, y))
            return true;
        int range = state.FogRule.SightRange;
        foreach (var unit in state.Units)
        {
            if (unit == null || unit.eliminated || unit.owner != owner)
                continue;
            if (CanUnitSeeTile(state, unit, x, y, range))
                return true;
        }
        return false;
    }

    /// <summary>owner 진영이 unit을 보는가. 자기 진영 유닛은 늘 보인다.</summary>
    public static bool IsUnitVisibleTo(SrpBattleState state, int owner, SrpUnitRuntime unit)
    {
        if (!IsActive(state) || unit == null || unit.owner == owner)
            return true;
        if (unit.eliminated)
            return false;
        foreach (var off in unit.footprintOffsets)
        {
            if (IsTileVisibleTo(state, owner, unit.anchorX + off.x, unit.anchorY + off.y))
                return true;
        }
        return false;
    }

    /// <summary>owner 진영이 보는 칸(Index 순). 안개가 꺼져 있으면 모두 true.</summary>
    public static bool[] ComputeVisibleTiles(SrpBattleState state, int owner)
    {
        if (state == null)
            return new bool[0];
        int size = state.Width * state.Height;
        var visible = new bool[size];
        if (!IsActive(state))
        {
            for (int i = 0; i < size; i++)
                visible[i] = true;
            return visible;
        }

        EnsureAlwaysVisible(state);
        var always = state.FogMemory.alwaysVisible;
        for (int i = 0; i < size && i < always.Length; i++)
            visible[i] = always[i];

        int range = state.FogRule.SightRange;
        foreach (var unit in state.Units)
        {
            if (unit == null || unit.eliminated || unit.owner != owner)
                continue;
            foreach (var off in unit.footprintOffsets)
            {
                int ex = unit.anchorX + off.x;
                int ey = unit.anchorY + off.y;
                for (int y = Mathf.Max(0, ey - range); y <= Mathf.Min(state.Height - 1, ey + range); y++)
                for (int x = Mathf.Max(0, ex - range); x <= Mathf.Min(state.Width - 1, ex + range); x++)
                {
                    int index = state.Index(x, y);
                    if (visible[index])
                        continue;
                    if (SrpLineOfSight.HasSight(state, ex, ey, x, y, FogSightRule))
                        visible[index] = true;
                }
            }
        }
        return visible;
    }

    /// <summary>owner 진영이 지금 보는 적 유닛.</summary>
    public static List<SrpUnitRuntime> GetVisibleEnemies(SrpBattleState state, int owner)
    {
        var list = new List<SrpUnitRuntime>();
        if (state == null)
            return list;
        foreach (var unit in state.Units)
        {
            if (unit == null || unit.eliminated || unit.owner == owner)
                continue;
            if (IsUnitVisibleTo(state, owner, unit))
                list.Add(unit);
        }
        return list;
    }

    /// <summary>
    /// 진영별 기억을 지금 상태에 맞게 갱신한다. 안개가 꺼져 있으면 아무것도 하지 않는다.
    /// 보이는 적은 위치를 기록하고, 기억한 칸이 지금 보이는데 그 적이 거기 없으면(보이지 않으면) 기억을 지운다.
    /// 쓰러진 적의 기억도 지운다. 지금 보이는 칸은 "본 적 있는 칸"에 더한다. 전투 진행(SrpBattleFlow)이 행동마다 부른다.
    /// </summary>
    public static void RefreshMemory(SrpBattleState state)
    {
        if (!IsActive(state))
            return;
        var memory = state.FogMemory;
        if (!memory.HasStartCenters)
            RecordStartCenters(state);

        foreach (int owner in CollectOwners(state))
        {
            var visible = ComputeVisibleTiles(state, owner);
            memory.MarkSeen(owner, visible);
            foreach (var unit in state.Units)
            {
                if (unit == null || unit.owner == owner)
                    continue;
                if (unit.eliminated)
                {
                    memory.ForgetLastSeen(owner, unit.id);
                    continue;
                }
                if (IsUnitOnVisibleTile(state, unit, visible))
                {
                    memory.SetLastSeen(owner, new SrpLastSeen
                    {
                        unitId = unit.id,
                        x = unit.anchorX,
                        y = unit.anchorY,
                        round = state.RoundNumber,
                    });
                    continue;
                }
                if (memory.TryGetLastSeen(owner, unit.id, out var seen)
                    && state.InBounds(seen.x, seen.y)
                    && visible[state.Index(seen.x, seen.y)])
                    memory.ForgetLastSeen(owner, unit.id);
            }
        }
    }

    /// <summary>각 진영 유닛 앵커의 평균을 시작 위치 중심으로 기록한다. 전투 시작 때 한 번.</summary>
    public static void RecordStartCenters(SrpBattleState state)
    {
        if (state == null || state.FogMemory == null)
            return;
        var sums = new Dictionary<int, int[]>();
        foreach (var unit in state.Units)
        {
            if (unit == null || unit.eliminated)
                continue;
            if (!sums.TryGetValue(unit.owner, out var sum))
            {
                sum = new int[3];
                sums[unit.owner] = sum;
            }
            sum[0] += unit.anchorX;
            sum[1] += unit.anchorY;
            sum[2]++;
        }
        foreach (var kv in sums)
        {
            int count = kv.Value[2];
            if (count <= 0)
                continue;
            state.FogMemory.SetStartCenter(kv.Key, new Vector2Int(
                Mathf.RoundToInt((float)kv.Value[0] / count),
                Mathf.RoundToInt((float)kv.Value[1] / count)));
        }
    }

    /// <summary>
    /// owner 진영이 아는 정보만 남긴 복제본(적 AI 판단, 화면의 위협 표시용). 보이는 적은 그대로 두고, 보이지 않는 적은 빼되
    /// includeLastSeen이면 마지막으로 본 위치가 있을 때 그 칸에 둔다(그 칸이 비어 있을 때). 기억한 적의 능력치는 지금 값을 그대로 쓴다.
    /// 복제본에서도 안개 판정은 그대로라, 기억한 위치의 적은 직접 공격 대상으로 고를 수 없다.
    /// </summary>
    public static SrpBattleState BuildKnowledgeView(SrpBattleState state, int owner, bool includeLastSeen = true)
    {
        var view = state.Clone();
        var hidden = new List<SrpUnitRuntime>();
        foreach (var unit in view.Units)
        {
            if (unit == null || unit.eliminated || unit.owner == owner)
                continue;
            if (!IsUnitVisibleTo(view, owner, unit))
                hidden.Add(unit);
        }
        foreach (var unit in hidden)
            view.Units.Remove(unit);

        foreach (var unit in hidden)
        {
            if (!includeLastSeen)
                break;
            if (!view.FogMemory.TryGetLastSeen(owner, unit.id, out var seen))
                continue;
            if (!view.CanStandAt(unit, seen.x, seen.y, unit.id))
                continue;
            unit.anchorX = seen.x;
            unit.anchorY = seen.y;
            // 기억한 칸이 지금 보이면(갱신 전 상태) 거기 없다는 뜻이므로 두지 않는다.
            if (IsUnitVisibleTo(view, owner, unit))
                continue;
            view.Units.Add(unit);
        }
        view.RebuildEngagements();
        return view;
    }

    /// <summary>owner 진영이 아는 적(보이는 적 + 기억한 적)이 있는가.</summary>
    public static bool HasKnownEnemies(SrpBattleState state, int owner)
    {
        if (state == null)
            return false;
        foreach (var unit in state.Units)
        {
            if (unit == null || unit.eliminated || unit.owner == owner)
                continue;
            if (IsUnitVisibleTo(state, owner, unit))
                return true;
            if (state.FogMemory != null && state.FogMemory.TryGetLastSeen(owner, unit.id, out _))
                return true;
        }
        return false;
    }

    static bool CanUnitSeeTile(SrpBattleState state, SrpUnitRuntime unit, int x, int y, int range)
    {
        foreach (var off in unit.footprintOffsets)
        {
            int ex = unit.anchorX + off.x;
            int ey = unit.anchorY + off.y;
            if (Mathf.Max(Mathf.Abs(x - ex), Mathf.Abs(y - ey)) > range)
                continue;
            if (SrpLineOfSight.HasSight(state, ex, ey, x, y, FogSightRule))
                return true;
        }
        return false;
    }

    static bool IsUnitOnVisibleTile(SrpBattleState state, SrpUnitRuntime unit, bool[] visible)
    {
        foreach (var off in unit.footprintOffsets)
        {
            int x = unit.anchorX + off.x;
            int y = unit.anchorY + off.y;
            if (state.InBounds(x, y) && visible[state.Index(x, y)])
                return true;
        }
        return false;
    }

    static bool IsAlwaysVisible(SrpBattleState state, int x, int y)
    {
        EnsureAlwaysVisible(state);
        var always = state.FogMemory.alwaysVisible;
        int index = state.Index(x, y);
        return index >= 0 && index < always.Length && always[index];
    }

    static void EnsureAlwaysVisible(SrpBattleState state)
    {
        var memory = state.FogMemory;
        int size = state.Width * state.Height;
        if (memory.alwaysVisible != null && memory.alwaysVisible.Length == size)
            return;
        var always = new bool[size];
        var rule = state.VictoryRule;
        if (rule != null && rule.interactionObjective && state.InteractionPoints != null)
        {
            foreach (var point in state.InteractionPoints)
            {
                if (point != null && point.effect == SrpInteractionEffect.VictoryObjective && state.InBounds(point.x, point.y))
                    always[state.Index(point.x, point.y)] = true;
            }
        }
        foreach (var mark in SrpVictory.GetConditionTiles(rule))
        {
            if (state.InBounds(mark.x, mark.y))
                always[state.Index(mark.x, mark.y)] = true;
        }
        memory.alwaysVisible = always;
    }

    static List<int> CollectOwners(SrpBattleState state)
    {
        var owners = new List<int>();
        if (state.PlayerOrder != null)
        {
            foreach (int owner in state.PlayerOrder)
            {
                if (!owners.Contains(owner))
                    owners.Add(owner);
            }
        }
        foreach (var unit in state.Units)
        {
            if (unit != null && !owners.Contains(unit.owner))
                owners.Add(unit.owner);
        }
        return owners;
    }
}
