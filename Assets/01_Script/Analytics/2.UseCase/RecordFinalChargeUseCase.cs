using System;

// 최종 강화 홀드의 시작과 취소를 남긴다. 끝까지 누른 홀드는 서버의 강화 기록에 남는다.
public class RecordFinalChargeUseCase
{
    private readonly AnalyticsEventManager _eventManager;
    private readonly EnhanceManager _enhanceManager;
    private readonly Func<double> _getNowMs;
    private double? _startedMs;

    public RecordFinalChargeUseCase(AnalyticsEventManager eventManager, EnhanceManager enhanceManager, Func<double> getNowMs)
    {
        _eventManager = eventManager;
        _enhanceManager = enhanceManager;
        _getNowMs = getNowMs;
        _eventManager.Discarded += Complete;
    }

    public void Start()
    {
        // 이미 누르고 있으면 버튼도 진행 시간을 처음부터 다시 세지 않는다.
        if (_startedMs.HasValue)
        {
            return;
        }

        _startedMs = _getNowMs();
        _eventManager.Record(AnalyticsEventType.FinalChargeStart, null, null, null);
    }

    public void Complete()
    {
        _startedMs = null;
    }

    // 떼거나 벗어나거나 버튼이 사라질 때마다 부른다. 홀드 하나에 한 번만 남긴다.
    public void Cancel()
    {
        double? startedMs = _startedMs;
        _startedMs = null;
        // 홀드를 마쳐 강화를 요청하면 Complete보다 먼저 버튼이 사라질 수 있다.
        if (startedMs == null || _enhanceManager.State == EnhanceState.Requesting)
        {
            return;
        }

        var data = new AnalyticsEventDataDto { DurationMs = (long)(_getNowMs() - startedMs.Value) };
        _eventManager.Record(AnalyticsEventType.FinalChargeCancel, null, data, null);
    }
}
