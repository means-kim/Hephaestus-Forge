using System;

// 탭과 앱이 모두 복귀한 다음 첫 프레임의 긴 delta를 버린다.
public sealed class BuffEffectClock
{
    private const float MaxFrameSeconds = 0.1f;

    private bool _focused = true;
    private bool _paused;
    private bool _skipFrame;

    public bool AcceptsInput => Visible && !_skipFrame;

    private bool Visible => _focused && !_paused;

    // 최종 타격 화면과 같은 상한이다. 한 프레임이 길어도 보지 못한 획득을 끝낸 것으로 치지 않는다.
    public static float Limit(float delta) => Math.Min(delta, MaxFrameSeconds);

    public void SetFocus(bool focused)
    {
        _focused = focused;
        _skipFrame |= !focused;
    }

    public void SetPaused(bool paused)
    {
        _paused = paused;
        _skipFrame |= paused;
    }

    public bool CanAdvance()
    {
        if (!Visible)
        {
            return false;
        }
        bool advance = !_skipFrame;
        _skipFrame = false;
        return advance;
    }
}
