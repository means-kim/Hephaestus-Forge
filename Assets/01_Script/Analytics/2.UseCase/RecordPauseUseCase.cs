using System;

// 게임을 멈춘 것과 이어서 한 것을 남긴다. 멈춘 채 타이틀로 나가면 이어서 한 것이 아니다.
public class RecordPauseUseCase
{
    private readonly AnalyticsEventManager _eventManager;
    private readonly AnalyticsConsentManager _consentManager;
    private readonly RunManager _runManager;
    private readonly PauseRunManager _pauseRunManager;
    private readonly Func<double> _getNowMs;
    private bool _isPaused;
    private double? _pausedMs;

    public RecordPauseUseCase(
        AnalyticsEventManager eventManager, AnalyticsConsentManager consentManager, RunManager runManager,
        PauseRunManager pauseRunManager, Func<double> getNowMs)
    {
        _eventManager = eventManager;
        _consentManager = consentManager;
        _runManager = runManager;
        _pauseRunManager = pauseRunManager;
        _getNowMs = getNowMs;
        // 참여하기 전에 멈췄으면 이어서 할 때도 남기지 않는다.
        _consentManager.Changed += () => _pausedMs = null;
        _pauseRunManager.Changed += Update;
    }

    private void Update()
    {
        bool isPaused = _pauseRunManager.State != PauseState.Playing;
        if (isPaused == _isPaused)
        {
            return;
        }

        _isPaused = isPaused;
        if (isPaused)
        {
            Pause();
        }
        else
        {
            Resume();
        }
    }

    private void Pause()
    {
        if (!_consentManager.IsCollecting)
        {
            return;
        }

        _pausedMs = _getNowMs();
        // 탭이나 창을 떠나서 멈춘 동안에는 일시정지 화면을 쓸 수 없다.
        string reason = _pauseRunManager.Available ? "manual" : "inactive";
        _eventManager.Record(AnalyticsEventType.Pause, null, new AnalyticsEventDataDto { Reason = reason }, null);
    }

    private void Resume()
    {
        double? pausedMs = _pausedMs;
        _pausedMs = null;
        if (pausedMs == null || !_runManager.IsPlaying)
        {
            return;
        }

        var data = new AnalyticsEventDataDto { DurationMs = (long)(_getNowMs() - pausedMs.Value) };
        _eventManager.Record(AnalyticsEventType.Resume, null, data, null);
    }
}
