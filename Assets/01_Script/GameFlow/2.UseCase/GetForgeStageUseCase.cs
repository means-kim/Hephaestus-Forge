using System;

// 대장간 단계가 정해지거나 오르면 알린다.
public class GetForgeStageUseCase
{
    private readonly RunStateManager _runStateManager;

    public GetForgeStageUseCase(RunStateManager runStateManager)
    {
        _runStateManager = runStateManager;
    }

    // 단계와 성장 연출 여부. 새 게임과 이어하기에서는 연출하지 않는다.
    public event Action<int, bool> Changed
    {
        add => _runStateManager.ForgeStageChanged += value;
        remove => _runStateManager.ForgeStageChanged -= value;
    }
}
