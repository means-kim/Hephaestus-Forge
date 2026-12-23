using Cysharp.Threading.Tasks;

// 탭 이탈과 타이틀 이동을 남기고 남은 이벤트를 보낸다. 결과를 기다리지 않으므로 화면 전환을 막지 않는다.
public class FlushAnalyticsUseCase
{
    private readonly AnalyticsEventManager _eventManager;
    private double? _awayMs;

    public FlushAnalyticsUseCase(AnalyticsEventManager eventManager)
    {
        _eventManager = eventManager;
        _eventManager.Discarded += () => _awayMs = null;
    }

    public void Execute()
    {
        _eventManager.FlushAsync().Forget();
    }

    // 포커스와 일시정지가 함께 알려도 한 번만 남긴다.
    public void SetAway(bool isAway, double nowMs)
    {
        if (isAway == _awayMs.HasValue)
        {
            return;
        }

        if (isAway)
        {
            _awayMs = nowMs;
            _eventManager.Record(AnalyticsEventType.BrowserInactive, null, null, null);
            Execute();
            return;
        }

        var data = new AnalyticsEventDataDto { DurationMs = (long)(nowMs - _awayMs.Value) };
        _awayMs = null;
        _eventManager.Record(AnalyticsEventType.BrowserActive, null, data, null);
    }

    public void ReturnToTitle()
    {
        _eventManager.Record(AnalyticsEventType.ReturnTitle, null, null, null);
        Execute();
    }
}
