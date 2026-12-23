using System;

// 진입 연출만 시간을 잰다. 홀드 진행률과 완료 판정은 기존 버튼이 관리한다.
public sealed class FinalChallengeSequence
{
    private bool _waitForEmpty;
    private double _elapsed;

    public bool Active { get; private set; }
    public float Duration { get; private set; }
    public float Age => (float)_elapsed;
    public bool Entering => Active && Age < Duration;
    public float ChargeSeconds { get; private set; }
    public float Gauge => Ramp(0, 0.3f);
    public float Energy => Ramp(0.3f, 0.6f);
    public float Rotation => Ramp(0.6f, 0.9f);
    public float Zoom => Ramp(0.9f, 1.2f);
    public float Surroundings => 1 - Ramp(1.2f, 1.4f);
    public bool Heartbeat => ChargeSeconds is >= 0.9f and < 1.4f;
    public bool Silent => ChargeSeconds >= 1.4f;

    public bool Enter(bool alreadySeen, bool resume = false, bool gaugeCleared = false)
    {
        if (Active)
        {
            return false;
        }
        Active = true;
        Duration = alreadySeen ? 1 : 3;
        _elapsed = resume ? Duration : 0;
        Interrupt(gaugeCleared);
        return true;
    }

    public bool AdvanceEntry(float delta)
    {
        if (!Entering)
        {
            return false;
        }
        _elapsed = Math.Min(Duration, _elapsed + Math.Max(0, delta));
        return !Entering;
    }

    public void ObserveGauge(float fill)
    {
        if (!Active || Entering)
        {
            return;
        }
        if (fill <= 0)
        {
            _waitForEmpty = false;
        }
        if (!_waitForEmpty)
        {
            ChargeSeconds = Math.Clamp(fill, 0, 1) * 1.5f;
        }
    }

    public void Interrupt(bool gaugeCleared = false)
    {
        ChargeSeconds = 0;
        // 이미 0을 확인했다면 다음 LateUpdate 전에 시작한 새 홀드도 표시한다.
        _waitForEmpty = Entering || !gaugeCleared;
    }

    public void Leave()
    {
        Active = false;
        Interrupt();
    }

    private float Ramp(float start, float end) =>
        Math.Clamp((ChargeSeconds - start) / (end - start), 0, 1);
}
