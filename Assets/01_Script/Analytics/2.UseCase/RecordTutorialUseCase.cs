using System;

// 튜토리얼 안내를 보여 준 것과 끝낸 것, 건너뛴 것을 남긴다. 다시 연 도움말은 단계로 세지 않는다.
public class RecordTutorialUseCase
{
    private const string FirstStep = "T01";

    private readonly AnalyticsEventManager _eventManager;
    private readonly AnalyticsConsentManager _consentManager;
    private readonly Func<double> _getNowMs;
    private string _stepId;
    private double? _shownMs;

    public RecordTutorialUseCase(
        AnalyticsEventManager eventManager, AnalyticsConsentManager consentManager, Func<double> getNowMs)
    {
        _eventManager = eventManager;
        _consentManager = consentManager;
        _getNowMs = getNowMs;
        // 참여하기 전에 나온 안내는 끝낼 때도 남기지 않는다.
        _consentManager.Changed += () => _shownMs = null;
    }

    // 지금 보이는 안내를 프레임마다 받는다. 안내가 없으면 null이다.
    public void Show(string stepId)
    {
        if (_stepId == stepId)
        {
            return;
        }

        _stepId = stepId;
        _shownMs = null;
        if (stepId == null || !_consentManager.IsCollecting)
        {
            return;
        }

        _shownMs = _getNowMs();
        if (stepId == FirstStep)
        {
            _eventManager.Record(AnalyticsEventType.TutorialStart, null, null, null);
        }

        _eventManager.Record(AnalyticsEventType.TutorialStepShown, stepId, null, null);
    }

    public void Complete(string stepId)
    {
        if (_stepId != stepId || _shownMs == null)
        {
            return;
        }

        var data = new AnalyticsEventDataDto { DurationMs = (long)(_getNowMs() - _shownMs.Value) };
        _shownMs = null;
        _eventManager.Record(AnalyticsEventType.TutorialStepCompleted, stepId, data, null);
    }

    // 서버가 단계를 필수로 받으므로 안내가 없을 때 건너뛰면 none을 적는다.
    public void Skip()
    {
        _shownMs = null;
        _eventManager.Record(AnalyticsEventType.TutorialSkip, _stepId ?? "none", null, null);
    }

    public void OpenHelp()
    {
        _eventManager.Record(AnalyticsEventType.TutorialHelpOpen, null, null, null);
    }
}
