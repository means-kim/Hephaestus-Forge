using UnityEngine;

// 탭 이탈, 타이틀 이동, 종료를 알려 남은 이벤트를 보내게 한다.
public class AnalyticsFlushBinder : MonoBehaviour
{
    private FlushAnalyticsUseCase _flushAnalyticsUseCase;
    private LeaveRunUseCase _leaveRunUseCase;

    public void Initialize(FlushAnalyticsUseCase flushAnalyticsUseCase, LeaveRunUseCase leaveRunUseCase)
    {
        _flushAnalyticsUseCase = flushAnalyticsUseCase;
        _leaveRunUseCase = leaveRunUseCase;
        _leaveRunUseCase.Left += Flush;
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        if (!hasFocus)
        {
            Flush();
        }
    }

    private void OnApplicationPause(bool isPaused)
    {
        if (isPaused)
        {
            Flush();
        }
    }

    private void OnApplicationQuit()
    {
        Flush();
    }

    private void OnDestroy()
    {
        if (_leaveRunUseCase != null)
        {
            _leaveRunUseCase.Left -= Flush;
        }
    }

    private void Flush()
    {
        _flushAnalyticsUseCase?.Execute();
    }
}
