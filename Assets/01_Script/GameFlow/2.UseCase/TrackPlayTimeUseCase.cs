// 화면이 켜져 있는 동안 플레이 시간을 저장하고, 화면을 떠나면 멈춘다.
public class TrackPlayTimeUseCase
{
    private readonly PlayTimeManager _playTimeManager;

    public TrackPlayTimeUseCase(PlayTimeManager playTimeManager)
    {
        _playTimeManager = playTimeManager;
    }

    public void Refresh()
    {
        _playTimeManager.SaveIfDue();
    }

    public void SetAway(bool isAway)
    {
        _playTimeManager.SetAway(isAway);
    }
}
