// 소비 여부는 애니메이션 중간값이 아니라 직전에 확정된 잔액과 비교한다.
public sealed class GoldDisplayCounter
{
    private readonly GoldCounter _counter;

    public GoldDisplayCounter(float duration)
    {
        _counter = new GoldCounter(duration);
    }

    public long Shown => _counter.Shown;
    public bool IsCounting => _counter.IsCounting;

    public void Snap(long balance) => _counter.Jump(balance);

    public void SetBalance(long balance)
    {
        if (balance < _counter.Target)
        {
            Snap(balance);
        }
        else if (balance > _counter.Target)
        {
            _counter.MoveTo(balance);
        }
    }

    public void Tick(float deltaTime)
    {
        if (IsCounting)
        {
            _counter.Tick(deltaTime);
        }
    }
}
