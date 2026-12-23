using System;
using Cysharp.Threading.Tasks;

public class OpenShopUseCase
{
    private readonly ShopManager _shop;

    private readonly ShowCurrencyChangesUseCase _notices;

    public OpenShopUseCase(ShopManager shop, ShowCurrencyChangesUseCase notices = null)
    {
        _shop = shop;
        _notices = notices;
    }

    public bool CanInteract => _shop.CanInteract;

    public void CancelApproval() => _shop.CancelApproval();

    public UniTask<bool> ApproveAsync(long version, Func<UniTask<bool?>> check, Func<UniTask<bool>> confirm)
    {
        return _shop.ApproveAsync(version, check, confirm);
    }

    public void DetachView()
    {
        _shop.DetachView();
    }

    // 팝업에 표시한 상품 버전을 확인한 것으로 저장한다.
    public void MarkSeen(long version)
    {
        _shop.MarkSeen(version);
    }

    public void NotifyShortage(int cost)
    {
        if (cost > 0 && CanInteract)
        {
            _notices?.NotifyShortage(CurrencyType.Ether, cost);
        }
    }

    // 교체 정산은 가격을 뺀 순환급액과 상한 초과량을 별도로 내려준다.
    public void ShowRefund(ShopResponseDto result)
    {
        if (result == null || result.EtherDelta <= 0)
        {
            return;
        }
        int received = result.EtherDelta - result.EtherOverflow;
        int balance = _shop.CurrentEther;
        _notices?.Execute(new CurrencyChangeDto
        {
            Currency = "ether",
            Reason = "relic_refund",
            Requested = result.EtherDelta,
            Actual = received,
            Overflow = result.EtherOverflow,
            Previous = balance - received,
            Current = balance
        });
    }

    public UniTask<bool> ExecuteAsync(bool open)
    {
        return UniTask.FromResult(_shop.SetOpen(open));
    }
}
