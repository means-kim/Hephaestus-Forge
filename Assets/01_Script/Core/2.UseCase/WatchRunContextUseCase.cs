using System;

// 상점 확률과 도감 성장표가 쓰는 회차 최고 단계와 콤보가 바뀌면 알린다. 회차 밖에서는 알리지 않는다.
public class WatchRunContextUseCase
{
    private readonly RunManager _runManager;
    private readonly RunStateManager _runStateManager;
    private readonly EnhanceManager _enhanceManager;
    private (int HighestLevel, int Combo)? _last;

    public WatchRunContextUseCase(
        RunManager runManager, RunStateManager runStateManager, EnhanceManager enhanceManager)
    {
        _runManager = runManager;
        _runStateManager = runStateManager;
        _enhanceManager = enhanceManager;
        _runManager.Entered += Refresh;
        _runManager.Left += () => _last = null;
        _enhanceManager.Changed += Refresh;
    }

    public event Action<int, int> Changed;

    public int Combo => _enhanceManager.GetDisplay().Combo;

    private void Refresh()
    {
        if (!_runManager.IsPlaying)
        {
            return;
        }

        var current = (_runStateManager.HighestLevel, Combo);
        if (_last == current)
        {
            return;
        }

        _last = current;
        Changed?.Invoke(current.HighestLevel, current.Combo);
    }
}
