using System;
using Cysharp.Threading.Tasks;

// 강화할 방법이 모두 사라지면 게임 오버 연출을 화면에 요청하고 끝날 때까지 기다린다.
public class PlayGameOverUseCase
{
    private readonly RunStateManager _runStateManager;

    public PlayGameOverUseCase(GameFlowManager gameFlowManager, RunStateManager runStateManager)
    {
        _runStateManager = runStateManager;
        gameFlowManager.PlayGameOver = PlayAsync;
    }

    // 이번 회차의 최고 강화 단계를 넘긴다.
    public event Func<int, UniTask> Requested;

    private UniTask PlayAsync()
    {
        return Requested?.Invoke(_runStateManager.HighestLevel) ?? UniTask.CompletedTask;
    }
}
