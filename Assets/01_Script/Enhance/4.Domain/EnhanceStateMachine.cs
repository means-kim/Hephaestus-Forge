using System;

// 강화 진행 단계를 관리한다. 진행 중이 아니면 장비의 상태로 정한다.
public class EnhanceStateMachine
{
    private const int FinalLevel = 100;

    private EnhanceState _phase = EnhanceState.Idle;

    public event Action Changed;

    public EnhanceState GetState(EquipmentInstance active, Guid? pausedEquipmentId)
    {
        if (_phase != EnhanceState.Idle || active == null)
        {
            return _phase;
        }

        if (active.CurrentLevel == FinalLevel)
        {
            return EnhanceState.Cleared;
        }

        return active.InstanceId == pausedEquipmentId ? EnhanceState.TargetReached : EnhanceState.Idle;
    }

    // 요청 → 연출(생략할 수 있다) → 대기 → Idle 순서로만 넘어간다.
    public void Enter(EnhanceState next)
    {
        bool canEnter = next switch
        {
            EnhanceState.Requesting => _phase == EnhanceState.Idle,
            EnhanceState.Animating => _phase == EnhanceState.Requesting,
            EnhanceState.SpecialAnimating => _phase == EnhanceState.Requesting,
            EnhanceState.Cooldown => _phase is EnhanceState.Requesting or EnhanceState.Animating or EnhanceState.SpecialAnimating,
            EnhanceState.Idle => true,
            _ => false
        };
        if (!canEnter)
        {
            throw new InvalidOperationException($"{_phase}에서 {next}(으)로 바꿀 수 없습니다.");
        }

        _phase = next;
        Changed?.Invoke();
    }
}
