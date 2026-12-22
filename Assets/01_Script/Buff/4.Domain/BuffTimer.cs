using System;

// B02의 유효 플레이 경과 시간을 잰다. 정지 토큰이 하나라도 남아 있으면 멈춘다.
public class BuffTimer
{
    private readonly Func<double> _getNowMs;
    private Guid? _instanceId;
    private double _durationMs;
    private double _elapsedMs;
    private double _resumedAtMs;
    private int _pauseCount;

    // getNowMs는 뒤로 가지 않는 시계여야 한다.
    public BuffTimer(Func<double> getNowMs)
    {
        _getNowMs = getNowMs;
    }

    public bool IsPaused => _pauseCount > 0;

    public double RemainingMs => Math.Max(0, _durationMs - GetElapsedMs());

    // 시간형 버프가 없으면 만료도 없다.
    public bool IsExpired => _instanceId.HasValue && RemainingMs <= 0;

    // 서버에 보낼 표본. 시간형 버프가 없으면 null이다.
    public BuffTimerSampleDto GetSample()
    {
        return _instanceId.HasValue
            ? new BuffTimerSampleDto { InstanceId = _instanceId.Value, ElapsedMs = (long)(_durationMs - RemainingMs) }
            : null;
    }

    // 같은 버프를 다시 받으면 서버 기록과 로컬 누계 중 큰 값을 쓴다. 늦은 응답이 시간을 되돌리지 않는다.
    public void Sync(Guid instanceId, double durationMs, double serverElapsedMs)
    {
        bool isSame = _instanceId == instanceId;
        _elapsedMs = isSame ? Math.Max(GetElapsedMs(), serverElapsedMs) : serverElapsedMs;
        _instanceId = instanceId;
        _durationMs = durationMs;
        _resumedAtMs = _getNowMs();
    }

    public void Clear()
    {
        _instanceId = null;
        _durationMs = 0;
        _elapsedMs = 0;
    }

    // 정지 사유마다 따로 부르고, 사유가 끝나면 받은 토큰을 Dispose한다.
    public IDisposable Pause()
    {
        _elapsedMs = GetElapsedMs();
        _pauseCount++;
        return new PauseToken(this);
    }

    private double GetElapsedMs()
    {
        return IsPaused ? _elapsedMs : _elapsedMs + _getNowMs() - _resumedAtMs;
    }

    private void Resume()
    {
        _pauseCount--;
        _resumedAtMs = _getNowMs();
    }

    private class PauseToken : IDisposable
    {
        private BuffTimer _timer;

        public PauseToken(BuffTimer timer)
        {
            _timer = timer;
        }

        // 두 번 반환해도 다른 사유의 정지를 풀지 않는다.
        public void Dispose()
        {
            _timer?.Resume();
            _timer = null;
        }
    }
}
