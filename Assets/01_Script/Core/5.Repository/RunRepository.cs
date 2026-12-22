using System.Collections.Generic;
using Cysharp.Threading.Tasks;

// 회차를 시작하고 불러온다.
public class RunRepository
{
    private readonly GameRequestManager _gameRequestManager;

    public RunRepository(GameRequestManager gameRequestManager)
    {
        _gameRequestManager = gameRequestManager;
    }

    // replaced가 있으면 그 회차를 마감하고 새로 시작한다.
    public virtual UniTask<RpcResponseDto<RunEntryDto>> StartAsync(string executionId, RunVersion replaced)
    {
        var payload = new Dictionary<string, string> { { "execution_id", executionId } };
        return _gameRequestManager.EnterAsync<RunEntryDto>("start_game", replaced?.RunId, replaced?.SaveVersion, payload);
    }

    // mode: check(타이틀 메뉴), sync(다시 맞추기), resume(이어하기)
    public virtual UniTask<RpcResponseDto<RunEntryDto>> LoadAsync(string mode, string executionId)
    {
        var payload = new Dictionary<string, string> { { "mode", mode }, { "execution_id", executionId } };
        return _gameRequestManager.EnterAsync<RunEntryDto>("load_game", null, null, payload);
    }
}
