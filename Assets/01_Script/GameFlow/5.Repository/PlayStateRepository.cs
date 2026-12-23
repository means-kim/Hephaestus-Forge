using Cysharp.Threading.Tasks;

// 시간과 도감 확인처럼 재화·장비와 무관한 진행 정보를 저장한다.
public class PlayStateRepository
{
    private readonly GameRequestManager _gameRequestManager;

    public PlayStateRepository(GameRequestManager gameRequestManager)
    {
        _gameRequestManager = gameRequestManager;
    }

    // 서버가 저장했으면 true다.
    public virtual UniTask<bool> SaveAsync(PlayStateDto state)
    {
        return _gameRequestManager.SendBackgroundAsync("update_play_state", state);
    }
}
