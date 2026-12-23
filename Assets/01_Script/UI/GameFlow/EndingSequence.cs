using UnityEngine;

public class EndingSequence
{
    public enum Phase { Birth, Detail, Codex, Story, Credits, Done }

    private double _elapsed;

    public Phase Current { get; private set; }
    public float Age => (float)_elapsed;
    public bool Released { get; private set; }
    public float CodexSeconds { get; }
    public float CreditSeconds { get; private set; } = 20;

    public EndingSequence(Phase start, bool category, bool full)
    {
        Current = start;
        CodexSeconds = full ? 5 : category ? 3 : 0;
    }

    public void MeasureCredits(float height, float viewport)
    {
        // 긴 명단은 한 화면을 통과할 시간을 최소 6초 보장한다.
        double progress = _elapsed / CreditSeconds;
        CreditSeconds = Mathf.Max(20, 6 * (1 + (height / Mathf.Max(1, viewport))));
        if (Current == Phase.Credits)
        {
            // 창 크기가 바뀌어도 읽던 지점에서 이어 간다.
            _elapsed = progress * CreditSeconds;
        }
    }

    public bool TickPresentation(float delta, bool visible)
    {
        // 탭 복귀 직후의 긴 프레임으로 독백이나 감사 문구가 사라지지 않게 한다.
        if (!visible)
        {
            SuspendInput();
            return false;
        }
        Tick(Mathf.Clamp(delta, 0, 0.1f));
        return true;
    }

    public void Tick(float delta)
    {
        _elapsed += delta;
        switch (Current)
        {
            case Phase.Birth when Age >= 7:
                Enter(Phase.Detail);
                break;
            case Phase.Codex when Age >= CodexSeconds:
                Enter(Phase.Story);
                break;
            case Phase.Story when Age >= 20:
                Enter(Phase.Credits);
                break;
            case Phase.Credits when Age >= CreditSeconds:
                Enter(Phase.Done);
                break;
        }
    }

    // 복귀에 사용한 입력을 초심 상세 확인으로 처리하지 않는다.
    public void SuspendInput() => Released = false;

    public void ReadInput(bool held, bool pressed)
    {
        if (Current != Phase.Detail)
        {
            return;
        }
        if (!Released)
        {
            Released = !held && !pressed;
            return;
        }
        if (pressed)
        {
            Enter(CodexSeconds > 0 ? Phase.Codex : Phase.Story);
        }
    }

    public static int StoryLine(float seconds) => seconds switch
    {
        < 8 => (int)(seconds / 2),
        < 10 => -1,
        < 19 => 4 + (int)((seconds - 10) / 3),
        _ => -1
    };

    private void Enter(Phase next)
    {
        Current = next;
        _elapsed = 0;
    }
}
