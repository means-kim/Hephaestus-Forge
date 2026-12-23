using Cysharp.Threading.Tasks;

// 화면을 떠나거나 회차에서 나올 때 남은 이벤트를 보낸다. 결과를 기다리지 않으므로 화면 전환을 막지 않는다.
public class FlushAnalyticsUseCase
{
    private readonly AnalyticsEventManager _eventManager;

    public FlushAnalyticsUseCase(AnalyticsEventManager eventManager)
    {
        _eventManager = eventManager;
    }

    public void Execute()
    {
        _eventManager.FlushAsync().Forget();
    }
}
