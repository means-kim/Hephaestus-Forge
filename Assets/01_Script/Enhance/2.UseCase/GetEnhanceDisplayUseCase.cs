using System;

// 강화 단계, 비용, 확률, 콤보, 목표를 화면에 넘긴다.
public class GetEnhanceDisplayUseCase
{
    private readonly EnhanceManager _enhanceManager;

    public GetEnhanceDisplayUseCase(EnhanceManager enhanceManager)
    {
        _enhanceManager = enhanceManager;
        _enhanceManager.Changed += () => Changed?.Invoke();
    }

    public event Action Changed;

    public EnhanceDisplay Execute()
    {
        return _enhanceManager.GetDisplay();
    }
}
