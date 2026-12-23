using System;
using System.Collections.Generic;

// 창을 연 것과 닫은 것, 열려 있던 시간을 남긴다.
public class RecordScreenUseCase
{
    private readonly AnalyticsEventManager _eventManager;
    private readonly AnalyticsConsentManager _consentManager;
    private readonly Func<double> _getNowMs;
    private readonly Dictionary<string, double> _openedMs = new();

    public RecordScreenUseCase(AnalyticsEventManager eventManager, AnalyticsConsentManager consentManager, Func<double> getNowMs)
    {
        _eventManager = eventManager;
        _consentManager = consentManager;
        _getNowMs = getNowMs;
        // 참여하기 전에 연 창은 닫을 때도 남기지 않는다.
        _consentManager.Changed += Reset;
        _eventManager.ReturningToTitle += CloseAll;
    }

    public event Action CollectionStarted;

    private void Reset()
    {
        _openedMs.Clear();
        if (_consentManager.IsCollecting)
        {
            CollectionStarted?.Invoke();
        }
    }

    public void Open(string screenId)
    {
        if (!_consentManager.IsCollecting)
        {
            return;
        }

        _openedMs[screenId] = _getNowMs();
        _eventManager.Record(AnalyticsEventType.ScreenOpen, screenId, null, null);
    }

    public void Close(string screenId)
    {
        if (!_openedMs.Remove(screenId, out double openedMs))
        {
            return;
        }

        var data = new AnalyticsEventDataDto { DurationMs = (long)(_getNowMs() - openedMs) };
        _eventManager.Record(AnalyticsEventType.ScreenClose, screenId, data, null);
    }

    private void CloseAll()
    {
        foreach (string screenId in new List<string>(_openedMs.Keys))
        {
            Close(screenId);
        }
    }
}
