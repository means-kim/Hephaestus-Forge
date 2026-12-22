public enum EnhanceState
{
    Idle,
    Requesting,
    Animating,
    SpecialAnimating,
    // 다음 강화까지 남은 최소 시간을 기다린다. 다른 행동은 할 수 있다.
    Cooldown,
    // 99강에서 멈춰 최종 강화나 다른 행동을 기다린다.
    TargetReached,
    Cleared
}
