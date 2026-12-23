// 화면이 켜져 있는 동안 플레이 시간을 저장하고, 화면을 떠나면 멈춘다.
public class TrackPlayTimeUseCase
{
    private readonly PlayTimeManager _playTimeManager;

    private readonly PauseRunManager _pause;

    public TrackPlayTimeUseCase(PlayTimeManager playTimeManager, PauseRunManager pause = null)
    {
        _pause = pause;
        _playTimeManager = playTimeManager;
    }

    public void Refresh()
    {
        _pause?.Refresh();
        _playTimeManager.SaveIfDue();
    }

    public void SetAway(bool isAway)
    {
        if (_pause == null)
        {
            _playTimeManager.SetAway(isAway);
            return;
        }
        _pause.SetAway(isAway);
    }
}
