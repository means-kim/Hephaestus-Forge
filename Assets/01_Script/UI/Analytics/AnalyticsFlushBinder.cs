using UnityEngine;

// 탭 이탈, 타이틀 이동, 종료를 알려 기록하고 남은 이벤트를 보내게 한다.
public class AnalyticsFlushBinder : MonoBehaviour
{
    private FlushAnalyticsUseCase _flushAnalyticsUseCase;
    private LeaveRunUseCase _leaveRunUseCase;
    private bool _isUnfocused;
    private bool _isPaused;

    public void Initialize(FlushAnalyticsUseCase flushAnalyticsUseCase, LeaveRunUseCase leaveRunUseCase)
    {
        _flushAnalyticsUseCase = flushAnalyticsUseCase;
        _leaveRunUseCase = leaveRunUseCase;
        _leaveRunUseCase.Left += _flushAnalyticsUseCase.ReturnToTitle;
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        _isUnfocused = !hasFocus;
        NotifyAway();
    }

    private void OnApplicationPause(bool isPaused)
    {
        _isPaused = isPaused;
        NotifyAway();
    }

    private void OnApplicationQuit()
    {
        _flushAnalyticsUseCase?.Execute();
    }

    private void OnDestroy()
    {
        if (_leaveRunUseCase != null)
        {
            _leaveRunUseCase.Left -= _flushAnalyticsUseCase.ReturnToTitle;
        }
    }

    private void NotifyAway()
    {
        _flushAnalyticsUseCase?.SetAway(_isUnfocused || _isPaused, Time.realtimeSinceStartupAsDouble * 1000);
    }
}
