using System;

// 강화 단계, 비용, 확률, 콤보, 목표를 화면에 넘긴다.
public class GetEnhanceDisplayUseCase
{
    private readonly EnhanceManager _enhanceManager;

    public GetEnhanceDisplayUseCase(EnhanceManager enhanceManager)
    {
        _enhanceManager = enhanceManager;
        _enhanceManager.Changed += () => Changed?.Invoke();
        _enhanceManager.Restored += () => Restored?.Invoke();
    }

    public event Action Changed;

    // 회차에 다시 들어왔다. 화면에 남은 이전 선택은 버린다.
    public event Action Restored;

    public EnhanceDisplay Execute()
    {
        return _enhanceManager.GetDisplay();
    }
}
