using System;

// 정지 사유가 하나도 없는 동안의 시간만 더한다.
public class PausableClock
{
    private readonly Func<double> _getNowMs;
    private double _runningMs;
    private double _resumedAtMs;
    private int _pauseCount;

    // getNowMs는 뒤로 가지 않는 시계여야 한다.
    public PausableClock(Func<double> getNowMs)
    {
        _getNowMs = getNowMs;
        _resumedAtMs = getNowMs();
    }

    public bool IsPaused => _pauseCount > 0;

    public double RunningMs => IsPaused ? _runningMs : _runningMs + _getNowMs() - _resumedAtMs;

    // 정지 사유마다 따로 부르고, 사유가 끝나면 받은 토큰을 Dispose한다.
    public IDisposable Pause()
    {
        _runningMs = RunningMs;
        _pauseCount++;
        return new PauseToken(this);
    }

    private void Resume()
    {
        _pauseCount--;
        _resumedAtMs = _getNowMs();
    }

    private class PauseToken : IDisposable
    {
        private PausableClock _clock;

        public PauseToken(PausableClock clock)
        {
            _clock = clock;
        }

        // 두 번 반환해도 다른 사유의 정지를 풀지 않는다.
        public void Dispose()
        {
            _clock?.Resume();
            _clock = null;
        }
    }
}
