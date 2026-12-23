// 화면에서 생긴 이벤트를 남긴다. 참여 중이 아니면 아무 일도 하지 않는다.
public class RecordAnalyticsEventUseCase
{
    private readonly AnalyticsEventManager _eventManager;

    public RecordAnalyticsEventUseCase(AnalyticsEventManager eventManager)
    {
        _eventManager = eventManager;
    }

    // eventType은 AnalyticsEventType에서 고른다. 필요한 값은 분석 ADR의 이벤트 표를 따른다.
    public void Execute(string eventType, string contentId = null, AnalyticsEventDataDto data = null, string requestId = null)
    {
        _eventManager.Record(eventType, contentId, data, requestId);
    }
}
