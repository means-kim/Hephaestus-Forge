using Cysharp.Threading.Tasks;

// 유물 구매나 상점 갱신 전에 부른다. true면 강화할 방법이 모두 사라질 수 있다고 경고하고 확인을 받는다.
// null이면 확인하지 못한 것이므로 구매나 갱신을 하지 않는다.
public class CheckLastChanceUseCase
{
    private readonly GameFlowManager _gameFlowManager;

    public CheckLastChanceUseCase(GameFlowManager gameFlowManager)
    {
        _gameFlowManager = gameFlowManager;
    }

    // replaceRelicSlot은 교체 구매로 빠지는 유물 칸이고, 빈칸에 넣으면 null이다.
    public UniTask<bool?> ForPurchaseAsync(int slotIndex, string relicId, int? replaceRelicSlot)
    {
        return _gameFlowManager.IsLastChanceAsync(new RecoveryActionDto
        {
            Type = RecoveryActionDto.PurchaseRelic,
            SlotIndex = slotIndex,
            RelicId = relicId,
            ReplaceRelicSlot = replaceRelicSlot
        });
    }

    public UniTask<bool?> ForRefreshAsync()
    {
        return _gameFlowManager.IsLastChanceAsync(new RecoveryActionDto { Type = RecoveryActionDto.RefreshShop });
    }
}
