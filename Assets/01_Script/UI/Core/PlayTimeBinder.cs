using UnityEngine;

// 프레임과 탭 이탈을 플레이 시간 기록에 알린다.
public class PlayTimeBinder : MonoBehaviour
{
    private TrackPlayTimeUseCase _trackPlayTimeUseCase;
    private bool _isUnfocused;
    private bool _isPaused;

    public void Initialize(TrackPlayTimeUseCase trackPlayTimeUseCase)
    {
        _trackPlayTimeUseCase = trackPlayTimeUseCase;
    }

    private void Update()
    {
        _trackPlayTimeUseCase?.Refresh();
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

    private void NotifyAway()
    {
        _trackPlayTimeUseCase?.SetAway(_isUnfocused || _isPaused);
    }
}
