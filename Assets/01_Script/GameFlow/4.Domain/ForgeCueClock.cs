using System;

// 대장간 단발 환경음을 울릴 때를 정한다. 소리마다 시계가 하나라 같은 소리가 겹쳐 예약되지 않는다.
public class ForgeCueClock
{
    private const int LastStage = 7;
    private const int LastFireStage = 3;

    private readonly ForgeCueTiming _timing;
    // 0 이상 1 이하의 난수
    private readonly Func<float> _random;
    private int _stage;
    private int _strikes;
    private float _quiet;
    private float _ember;
    private float _chain;

    public ForgeCueClock(ForgeCueTiming timing, Func<float> random)
    {
        _timing = timing;
        _random = random;
    }

    private bool IsActive => _stage > 0 && _stage <= LastStage;

    // 단계가 바뀌면 처음부터 다시 센다. 성장 때 울리는 장작과 풀무가 바로 이어 반복되지 않는다. 0은 쉬는 상태다.
    public void Enter(int stage)
    {
        if (_stage == stage)
        {
            return;
        }
        _stage = stage;
        _strikes = 0;
        _quiet = 0;
        _ember = Pick(_timing.EmberMin, _timing.EmberMax);
        _chain = Pick(_timing.ChainMin, _timing.ChainMax);
    }

    // 이번 타격에 풀무를 울리면 true다.
    public bool Strike()
    {
        if (!IsActive)
        {
            return false;
        }
        _quiet = 0;
        _strikes++;
        return _strikes % Math.Max(1, _timing.BellowsStrikes) == 0;
    }

    public ForgeCue Advance(float delta)
    {
        if (!IsActive)
        {
            return ForgeCue.None;
        }
        ForgeCue cues = AdvanceCool(delta);
        // 장작은 화덕이 보이는 장면에서만 튄다.
        if (_stage <= LastFireStage && IsDue(ref _ember, delta, _timing.EmberMin, _timing.EmberMax))
        {
            cues |= ForgeCue.Ember;
        }
        if (IsDue(ref _chain, delta, _timing.ChainMin, _timing.ChainMax))
        {
            cues |= ForgeCue.Chain;
        }
        return cues;
    }

    // 연타가 끝난 뒤 한 번만 식힌다. 한 번만 친 것은 연타로 보지 않는다.
    private ForgeCue AdvanceCool(float delta)
    {
        if (_strikes == 0)
        {
            return ForgeCue.None;
        }
        _quiet += delta;
        if (_quiet < _timing.CoolDelay)
        {
            return ForgeCue.None;
        }
        bool wasCombo = _strikes > 1;
        _strikes = 0;
        return wasCombo ? ForgeCue.Cool : ForgeCue.None;
    }

    private bool IsDue(ref float remaining, float delta, float min, float max)
    {
        remaining -= delta;
        if (remaining > 0)
        {
            return false;
        }
        remaining = Pick(min, max);
        return true;
    }

    private float Pick(float min, float max) => min + (max - min) * _random();
}
