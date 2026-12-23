// 판매와 유물 단축키를 쓴 것과, 요청이나 연출 때문에 막힌 것을 남긴다. 화면이 같은 입력을 처리하기 전에 부른다.
public class RecordShortcutUseCase
{
    private readonly AnalyticsEventManager _eventManager;
    private readonly RunManager _runManager;
    private readonly RequestStatusManager _requestStatusManager;
    private readonly SellManager _sellManager;

    public RecordShortcutUseCase(
        AnalyticsEventManager eventManager, RunManager runManager, RequestStatusManager requestStatusManager,
        SellManager sellManager)
    {
        _eventManager = eventManager;
        _runManager = runManager;
        _requestStatusManager = requestStatusManager;
        _sellManager = sellManager;
    }

    public void Execute(string shortcutId)
    {
        if (!_runManager.IsPlaying)
        {
            return;
        }

        if (_sellManager.CanSell)
        {
            _eventManager.Record(AnalyticsEventType.ShortcutUsed, shortcutId, null, null);
            return;
        }

        string reason = _requestStatusManager.Status == RequestStatus.Idle ? "unavailable" : "requesting";
        _eventManager.Record(AnalyticsEventType.InputBlocked, shortcutId, new AnalyticsEventDataDto { Reason = reason }, null);
    }
}
