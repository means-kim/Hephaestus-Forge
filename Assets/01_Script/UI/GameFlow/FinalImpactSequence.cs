using System;

// 서버에서 확정한 결과의 표시 시간만 관리한다. 도감 완성은 이 구간 뒤에 재생한다.
public sealed class FinalImpactSequence
{
    public const float StrikeSeconds = 1f;
    public const float DefenseSeconds = 2.5f;
    public const float DestructionSeconds = 3f;

    private double _elapsed;
    private bool _skipResumeFrame;

    public FinalImpactSequence(EnhancePresentationPlan plan)
    {
        Plan = plan;
        Duration = plan.Result.IsDestroyed ? DestructionSeconds : StrikeSeconds;
        if (plan.Protection == ProtectionKind.FullProtection)
        {
            Duration = DefenseSeconds;
        }
    }

    public EnhancePresentationPlan Plan { get; }
    public float Age => (float)_elapsed;
    public float Duration { get; }
    public bool Striking => Age < StrikeSeconds;
    public bool Defending => !Striking && Duration == DefenseSeconds;
    public bool Finished => Age >= Duration;

    public void Suspend() => _skipResumeFrame = true;

    public void Advance(float delta, bool visible)
    {
        if (!visible || _skipResumeFrame)
        {
            _skipResumeFrame = !visible;
            return;
        }
        if (delta > 0)
        {
            _elapsed = Math.Min(Duration, _elapsed + Math.Min(delta, 0.1f));
        }
    }
}
