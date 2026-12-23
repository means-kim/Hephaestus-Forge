using System;

// B02의 유효 플레이 경과 시간을 잰다. 정지 토큰이 하나라도 남아 있으면 멈춘다.
public class BuffTimer
{
    private readonly PausableClock _clock;
    private Guid? _instanceId;
    private double _durationMs;

    // B02의 경과가 0이던 시점. 시계의 누계로 적는다.
    private double _startedAtMs;

    // getNowMs는 뒤로 가지 않는 시계여야 한다.
    public BuffTimer(Func<double> getNowMs)
    {
        _clock = new PausableClock(getNowMs);
    }

    public bool IsActive => _instanceId.HasValue && RemainingMs > 0;

    public bool IsPaused => _clock.IsPaused;

    // B02가 없어도 흐르는 누계. 실제 플레이 시간은 B02와 정지 사유가 같다.
    public double RunningMs => _clock.RunningMs;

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
        // 두 번 읽으면 두 시점 사이의 시간이 동기화할 때마다 사라진다.
        double now = _clock.RunningMs;
        double elapsedMs = _instanceId == instanceId ? Math.Max(now - _startedAtMs, serverElapsedMs) : serverElapsedMs;
        _startedAtMs = now - elapsedMs;
        _instanceId = instanceId;
        _durationMs = durationMs;
    }

    public void Clear()
    {
        _instanceId = null;
        _durationMs = 0;
    }

    public IDisposable Pause()
    {
        return _clock.Pause();
    }

    private double GetElapsedMs()
    {
        return _clock.RunningMs - _startedAtMs;
    }
}
