// 이벤트가 생긴 순간의 회차와 플레이 시간
public class AnalyticsRunContext
{
    public AnalyticsRunContext(string runId, PlayTimeDto playTime)
    {
        RunId = runId;
        PlayTime = playTime;
    }

    public string RunId { get; }

    public PlayTimeDto PlayTime { get; }
}
