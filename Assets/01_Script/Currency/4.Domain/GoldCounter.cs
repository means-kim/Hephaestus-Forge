// 골드 숫자가 늘어날 때 보여 줄 중간값을 계산한다. 줄어들 때는 바로 바뀐다.
public class GoldCounter
{
    private readonly float _duration;
    private long _from;
    private float _elapsed;

    public GoldCounter(float duration)
    {
        _duration = duration;
    }

    public long Shown { get; private set; }

    public long Target { get; private set; }

    public bool IsCounting => Shown != Target;

    public void Jump(long target)
    {
        Target = target;
        Shown = target;
    }

    // 세는 도중에 부르면 지금 보이는 값에서 최신 값까지 이어서 센다.
    public void MoveTo(long target)
    {
        if (target <= Shown)
        {
            Jump(target);
            return;
        }

        _from = Shown;
        _elapsed = 0;
        Target = target;
    }

    public void Tick(float deltaTime)
    {
        _elapsed += deltaTime;
        Shown = _elapsed >= _duration ? Target : _from + (long)((Target - _from) * (double)(_elapsed / _duration));
    }
}
