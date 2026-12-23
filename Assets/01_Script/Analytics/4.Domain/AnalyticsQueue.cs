using System.Collections.Generic;
using System.Linq;

// 아직 보내지 못한 이벤트. 실행 중 메모리에만 두고 발생한 순서를 지킨다.
public class AnalyticsQueue
{
    public const int Capacity = 1000;
    public const int BatchSize = 30;

    private readonly List<AnalyticsEventDto> _waiting = new();

    // 서버에 보내고 응답을 기다리는 묶음. 끝날 때까지 바꾸지 않는다.
    private IReadOnlyList<AnalyticsEventDto> _sending;

    // 맨 앞에 있는 이벤트 중 서버가 일시 실패로 돌려준 수
    private int _retryCount;

    public int Count => _waiting.Count + (_sending?.Count ?? 0);

    public bool HasWaiting => _waiting.Count > 0;

    public bool HasFullBatch => _waiting.Count >= BatchSize;

    public bool HasRetry => _retryCount > 0;

    public void Add(AnalyticsEventDto analyticsEvent)
    {
        _waiting.Add(analyticsEvent);
        if (Count <= Capacity)
        {
            return;
        }

        // 보내는 중인 묶음은 버리지 않고, 기다리는 것 중 가장 오래된 것부터 버린다.
        _waiting.RemoveAt(0);
        if (HasRetry)
        {
            _retryCount--;
        }
    }

    // 일시 실패한 것이 있으면 그것만 다시 묶는다.
    public IReadOnlyList<AnalyticsEventDto> TakeBatch()
    {
        _sending = _waiting.Take(HasRetry ? _retryCount : BatchSize).ToArray();
        _waiting.RemoveRange(0, _sending.Count);
        _retryCount = 0;
        return _sending;
    }

    // 보낸 묶음을 끝내고, 다시 보낼 이벤트만 원래 자리인 맨 앞으로 되돌린다.
    public void Complete(ICollection<string> retryIds)
    {
        AnalyticsEventDto[] retries = _sending.Where(sent => retryIds.Contains(sent.EventId)).ToArray();
        _waiting.InsertRange(0, retries);
        _retryCount = retries.Length;
        _sending = null;
    }

    public void Clear()
    {
        _waiting.Clear();
        _sending = null;
        _retryCount = 0;
    }
}
