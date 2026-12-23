using System;
using Cysharp.Threading.Tasks;

public class OpenShopUseCase
{
    private readonly ShopManager _shop;

    public OpenShopUseCase(ShopManager shop)
    {
        _shop = shop;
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

    public UniTask<bool> ExecuteAsync(bool open)
    {
        return UniTask.FromResult(_shop.SetOpen(open));
    }
}
