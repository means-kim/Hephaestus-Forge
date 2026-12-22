using Cysharp.Threading.Tasks;

public class OpenShopUseCase
{
    private readonly ShopManager _shop;

    public OpenShopUseCase(ShopManager shop)
    {
        _shop = shop;
    }

    public bool CanInteract => _shop.CanInteract;

    public void DetachView()
    {
        _shop.DetachView();
    }

    public UniTask<bool> ExecuteAsync(bool open)
    {
        return UniTask.FromResult(_shop.SetOpen(open));
    }
}
