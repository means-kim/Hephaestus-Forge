using Cysharp.Threading.Tasks;

// 활성 장비를 한 번 강화한다. 지금 강화할 수 없으면 입력을 버리고 골드가 부족할 때만 안내한다.
public class EnhanceUseCase
{
    private readonly EnhanceManager _enhanceManager;
    private readonly PlayTimeManager _playTimeManager;
    private readonly PlayEnhanceEffectUseCase _playEnhanceEffectUseCase;
    private readonly ShowCurrencyChangesUseCase _showCurrencyChangesUseCase;

    public EnhanceUseCase(
        EnhanceManager enhanceManager, PlayTimeManager playTimeManager,
        PlayEnhanceEffectUseCase playEnhanceEffectUseCase, ShowCurrencyChangesUseCase showCurrencyChangesUseCase)
    {
        _enhanceManager = enhanceManager;
        _playTimeManager = playTimeManager;
        _playEnhanceEffectUseCase = playEnhanceEffectUseCase;
        _showCurrencyChangesUseCase = showCurrencyChangesUseCase;
    }

    // 골드 부족 안내는 허용하되, 대기 중 눌린 입력은 UI가 보관하지 않는다.
    public bool CanReceiveInput => _enhanceManager.Judge(false) != EnhanceBlock.Unavailable;

    public (int Session, System.Guid? EquipmentId) InputTarget => _enhanceManager.InputTarget;

    public async UniTask ExecuteAsync()
    {
        EnhanceBlock block = _enhanceManager.Judge(false);
        if (block == EnhanceBlock.InsufficientGold)
        {
            NotifyShortage();
        }

        if (block != EnhanceBlock.None)
        {
            return;
        }

        var response = await _enhanceManager.EnhanceAsync(
            _playTimeManager.Current, _playEnhanceEffectUseCase.StrikeAsync, _playEnhanceEffectUseCase.RevealAsync);
        if (response?.ErrorCode == RpcErrorCode.InsufficientGold)
        {
            NotifyShortage();
        }
    }

    private void NotifyShortage()
    {
        _showCurrencyChangesUseCase.NotifyShortage(CurrencyType.Gold, _enhanceManager.Cost);
    }
}
