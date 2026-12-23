// 탭과 앱이 모두 복귀한 다음 첫 프레임의 긴 delta를 버린다.
public sealed class BuffEffectClock
{
    private bool _focused = true;
    private bool _paused;
    private bool _skipFrame;

    public bool AcceptsInput => Visible && !_skipFrame;

    private bool Visible => _focused && !_paused;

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
