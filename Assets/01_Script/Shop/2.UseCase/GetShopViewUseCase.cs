using System;
using System.Linq;
using Cysharp.Threading.Tasks;

public class GetShopViewUseCase
{
    private readonly ShopManager _shop;
    private readonly GetSynergyCandidatesUseCase _candidates;
    private readonly PreviewSynergyChangeUseCase _preview;

    public GetShopViewUseCase(ShopManager shop, GetSynergyCandidatesUseCase candidates, PreviewSynergyChangeUseCase preview)
    {
        _shop = shop;
        _candidates = candidates;
        _preview = preview;
    }

    public event Action Changed
    {
        add => _shop.Changed += value;
        remove => _shop.Changed -= value;
    }

    public ShopConfigDto Config => _shop.Config;

    // 유물 막대의 발동 연출을 건드리지 않고 상점 표시만 갱신한다.
    public event Action RefundChanged
    {
        add => _shop.RefundChanged += value;
        remove => _shop.RefundChanged -= value;
    }

    public async UniTask<ShopViewData> ExecuteAsync(int highest, int combo, decimal rareBonus = 0, decimal legendaryBonus = 0)
    {
        var data = _shop.View(highest, combo, rareBonus, legendaryBonus);
        var offers = data.Cards.Where(c => !c.Slot.IsPurchased).Select(c => c.Slot.RelicId);
        var candidates = await _candidates.ExecuteAsync(offers);
        foreach (var card in data.Cards)
        {
            string id = card.Slot.RelicId;
            if (candidates.TryGetValue(id, out var ids))
            {
                card.Candidates = ids;
            }

            if (card.State == ShopPurchaseState.Available)
            {
                card.Synergy = await _preview.ExecuteAsync(id);
            }

            foreach (var option in card.Choices)
            {
                option.Synergy = await _preview.ExecuteAsync(id, option.Move.Removed.RelicId);
            }
        }

        return data;
    }
}
