// 이어진 망치질을 세어 풀무와 냉각음을 낼 때를 정한다.
public sealed class ForgeStrikeRhythm
{
    // 가장 빠른 0.2초 연타에서도 1.6초마다 울려 1.4초짜리 풀무음이 겹치지 않는다.
    public const int BellowsStrikes = 8;

    // 이 시간 동안 망치질이 없으면 연타가 끝난 것으로 본다.
    public const float QuietSeconds = 1.5f;

    private int _strikes;
    private float _quiet;

    // 풀무를 밟을 차례면 true다.
    public bool Strike()
    {
        _quiet = 0;
        _strikes++;
        return _strikes % BellowsStrikes == 0;
    }

    // 풀무가 울린 연타 뒤 조용해지는 순간에 한 번만 true다.
    public bool Advance(float delta)
    {
        if (_strikes == 0)
        {
            return false;
        }
        _quiet += delta;
        if (_quiet < QuietSeconds)
        {
            return false;
        }
        bool cooled = _strikes >= BellowsStrikes;
        Reset();
        return cooled;
    }

    public void Reset()
    {
        _strikes = 0;
        _quiet = 0;
    }
}
