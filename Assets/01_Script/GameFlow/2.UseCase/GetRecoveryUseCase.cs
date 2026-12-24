using System;

// 골드가 모자랄 때 보여 줄 회생 안내를 화면에 넘긴다.
public class GetRecoveryUseCase
{
    private readonly GameFlowManager _gameFlowManager;

    public GetRecoveryUseCase(GameFlowManager gameFlowManager)
    {
        _gameFlowManager = gameFlowManager;
    }

    public bool IsPending => _gameFlowManager.IsRecoveryPending;

    public event Action Changed
    {
        add => _gameFlowManager.Changed += value;
        remove => _gameFlowManager.Changed -= value;
    }

    // 회생 안내가 필요 없으면 null이다.
    public RecoveryDto Execute()
    {
        RecoveryDto recovery = _gameFlowManager.Recovery;
        return recovery?.IsRecoverable == true ? recovery : null;
    }
}
