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

    // 포커스를 잃지 않고 종료할 때도 마지막 저장을 요청한다. 이미 이탈했다면 관리자가 중복을 막는다.
    private void OnApplicationQuit()
    {
        _trackPlayTimeUseCase?.SetAway(true);
    }

    private void NotifyAway()
    {
        _trackPlayTimeUseCase?.SetAway(_isUnfocused || _isPaused);
    }
}
