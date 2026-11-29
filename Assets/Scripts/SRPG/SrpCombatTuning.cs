using UnityEngine;

/// <summary>
/// 전투 반응 규칙 켜기/끄기와 수치(순수 데이터, 웹 데이터 에디터 작업).
/// 기획 실험에서 패링·회피·측후면 보너스를 빼 보거나 회피 확률을 바꿔 보려고 둔다. 기본값은 지금 코드 동작과 같다.
/// <see cref="SrpAiTuning"/>처럼 전투를 시작할 때 전투 상태(<see cref="SrpBattleState.CombatTuning"/>)에 복사해,
/// 런타임·예상 표시·AI 시뮬레이션이 같은 값을 쓰고 테스트끼리 전역 값을 공유하지 않는다.
/// 런타임은 실험 설정 파일(srpg-settings.json의 combat 묶음)의 값을 넣는다. 판정은 <see cref="SrpCombatResolver"/>가 한다.
/// </summary>
[System.Serializable]
public sealed class SrpCombatTuning
{
    public const int DefaultDodgeBaseChancePercent = 50;
    public const int MinDodgeBaseChancePercent = 0;
    public const int MaxDodgeBaseChancePercent = 100;

    /// <summary>패링(ParryUser 태그 유닛의 정면 근접 반응). 끄면 패링 판정이 아예 나오지 않는다.</summary>
    public bool parryEnabled = true;

    /// <summary>회피(공격 태세 유닛의 원거리 공격 회피). 끄면 회피 시도가 없고 예상 표시에도 나오지 않는다.</summary>
    public bool dodgeEnabled = true;

    /// <summary>
    /// 회피 기준 성공률(%). 정면에서 속도가 같은 상대의 공격을 피할 확률이다.
    /// 측면·후면 감점과 속도 보정을 더한 뒤 최소 10, 최대 80으로 자르는 규칙은 그대로다.
    /// </summary>
    public int dodgeBaseChancePercent = DefaultDodgeBaseChancePercent;

    /// <summary>측면(+1/+1)·후면(+2/+2) 공격의 추가 피해. 끄면 방향과 관계없이 같은 피해를 준다(회피 확률 감점은 그대로).</summary>
    public bool directionalBonusEnabled = true;

    public int DodgeBaseChancePercent => Mathf.Clamp(dodgeBaseChancePercent, MinDodgeBaseChancePercent, MaxDodgeBaseChancePercent);

    public static SrpCombatTuning CreateDefault()
    {
        return new SrpCombatTuning();
    }

    public SrpCombatTuning Clone()
    {
        return (SrpCombatTuning)MemberwiseClone();
    }

    /// <summary>기본값과 같은가(로비 요약에서 생략하는 데 쓴다).</summary>
    public bool IsDefault =>
        parryEnabled && dodgeEnabled && directionalBonusEnabled
        && dodgeBaseChancePercent == DefaultDodgeBaseChancePercent;
}
