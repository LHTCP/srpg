using UnityEngine;

/// <summary>
/// 적 AI 판단 기준 중 기획이 정해지지 않아 실험해 볼 값(순수 데이터, 13차).
/// 11차에서 <see cref="SrpEnemyAi"/>의 상수였던 위험 회피 기준을 옮겼다. 기본값은 그 상수와 같다.
/// 이동 규칙(<see cref="SrpMoveRule"/>)처럼 전투를 시작할 때 전투 상태(<see cref="SrpBattleState.AiTuning"/>)에 복사해,
/// 런타임과 AI 시뮬레이션이 같은 값을 쓰고 테스트끼리 전역 값을 공유하지 않는다.
/// 런타임은 실험 설정 파일(srpg-settings.json)의 값을 넣는다. 시뮬레이션 임계치 테스트는 기본값으로 돈다.
/// </summary>
[System.Serializable]
public sealed class SrpAiTuning
{
    public const bool DefaultAvoidDangerForShooters = true;
    public const int DefaultAvoidDangerHpPercent = 50;
    public const int DefaultDangerousTilePenalty = 150;

    public const int MinAvoidDangerHpPercent = 0;
    public const int MaxAvoidDangerHpPercent = 100;
    public const int MinDangerousTilePenalty = 0;
    public const int MaxDangerousTilePenalty = 1000;

    /// <summary>사격 역할(주무장이 총기)은 핵심 유닛이 아니어도 다음 적 차례에 쓰러질 수 있는 칸을 피한다.</summary>
    public bool avoidDangerForShooters = DefaultAvoidDangerForShooters;

    /// <summary>HP가 최대치의 이 비율(%) 이하인 유닛도 위험한 칸을 피한다. 0이면 쓰지 않는다.</summary>
    public int avoidDangerHpPercent = DefaultAvoidDangerHpPercent;

    /// <summary>
    /// 핵심 유닛이 아닌 유닛이 위험한 칸에 설 때의 감점. 기본 150은 공격 칸 가산(100)보다 크고
    /// 처단(200)·목표 확보(300)보다 작다. 0이면 이동할 칸을 고를 때 감점하지 않는다
    /// (이미 위험한 칸에 있을 때의 후퇴와 접근 경로에서 위험한 칸을 건너뛰는 판단은 그대로다).
    /// </summary>
    public int dangerousTilePenalty = DefaultDangerousTilePenalty;

    public int AvoidDangerHpPercent => Mathf.Clamp(avoidDangerHpPercent, MinAvoidDangerHpPercent, MaxAvoidDangerHpPercent);

    public int DangerousTilePenalty => Mathf.Clamp(dangerousTilePenalty, MinDangerousTilePenalty, MaxDangerousTilePenalty);

    public static SrpAiTuning CreateDefault()
    {
        return new SrpAiTuning();
    }

    public SrpAiTuning Clone()
    {
        return (SrpAiTuning)MemberwiseClone();
    }

    /// <summary>기본값과 같은가(로비 요약에서 "기본"으로 줄여 쓰는 데 쓴다).</summary>
    public bool IsDefault =>
        avoidDangerForShooters == DefaultAvoidDangerForShooters
        && avoidDangerHpPercent == DefaultAvoidDangerHpPercent
        && dangerousTilePenalty == DefaultDangerousTilePenalty;
}
