using Cysharp.Threading.Tasks;

// 자동 보관 목표를 켜고 끈다. 목표는 다음 회차에도 남는다.
public class SetEnhanceTargetUseCase
{
    private readonly EnhanceManager _enhanceManager;

    public SetEnhanceTargetUseCase(EnhanceManager enhanceManager)
    {
        _enhanceManager = enhanceManager;
    }

    // 마지막으로 정한 목표. 꺼 두어도 남아 있고, 정한 적이 없으면 null이다.
    public int? TargetLevel => _enhanceManager.TargetLevel;

    public (int Min, int Max) Range => (_enhanceManager.Config.MinTargetLevel, _enhanceManager.Config.MaxTargetLevel);

    public bool CanSave => _enhanceManager.CanSetTarget;

    // 창이 열린 동안 누른 Space와 클릭은 뒤의 검을 강화하지 않는다.
    public void SetOpen(bool isOpen)
    {
        _enhanceManager.IsTargetOpen = isOpen;
    }

    public bool CanStep(int level, int amount)
    {
        return TargetLevelRule.CanStep(_enhanceManager.Config, level, amount);
    }

    // 목표에 닿았을 때 보관함이 가득 차 있으면 자동으로 팔린다는 안내가 필요한지 알려 준다.
    public bool WarnsAutoSale(int level)
    {
        return _enhanceManager.WarnsAutoSale(level);
    }

    // 범위를 벗어났거나 다른 행동이 진행 중이면 false다.
    public async UniTask<bool> EnableAsync(int level)
    {
        if (!TargetLevelRule.IsValid(_enhanceManager.Config, level))
        {
            return false;
        }

        var response = await _enhanceManager.SetTargetAsync(level, true);
        return response?.Success == true;
    }

    public async UniTask<bool> DisableAsync()
    {
        var response = await _enhanceManager.SetTargetAsync(_enhanceManager.TargetLevel, false);
        return response?.Success == true;
    }
}
