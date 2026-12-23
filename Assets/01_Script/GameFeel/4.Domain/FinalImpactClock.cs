using System;

// 최종 화면과 공통 게임필은 탭 복귀 프레임을 똑같이 제외해야 기록음이 먼저 들리지 않는다.
public sealed class FinalImpactClock
{
    public const float StrikeSeconds = 1f;
    private double _elapsed;
    private bool _skipResumeFrame;

    public float Age => (float)_elapsed;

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
            _elapsed += Math.Min(delta, 0.1f);
        }
    }
}
