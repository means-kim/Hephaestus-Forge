using System;
using System.Collections.Generic;
using System.Linq;

public class ShopReplacement
{
    private readonly int _ether;
    private readonly int _price;
    private readonly IReadOnlyDictionary<string, RelicDto> _catalog;

    // 교체 대상 칸에 그릴 유물 그림
    public string RemovedAssetKey =>
        _catalog != null && _catalog.TryGetValue(Move.Removed.RelicId, out RelicDto relic) ? relic.AssetKey : null;

    public ShopReplacement(RelicMovePreview move, int ether, int price, int limit,
        IReadOnlyDictionary<string, RelicDto> catalog = null)
    {
        _catalog = catalog;
        Move = move;
        _ether = ether;
        _price = price;
        int net = ether + move.Refund - price;
        Missing = Math.Max(0, -net);
        Balance = Math.Clamp(net, 0, limit);
        Overflow = Math.Max(0, net - limit);
    }

    public RelicMovePreview Move { get; }
    public SynergyPreview Synergy { get; set; }
    public int Missing { get; }
    public int Balance { get; }
    public int Overflow { get; }

    private UserRelicDto Incoming => Move.After.Slots.FirstOrDefault(item => item.SlotIndex == Move.Removed.SlotIndex);

    private RelicDto Find(string id)
    {
        if (id == null || _catalog == null)
        {
            return null;
        }
        return _catalog.TryGetValue(id, out var relic) ? relic : null;
    }

    private string NameOf(string id)
    {
        string name = Find(id)?.Name;
        return string.IsNullOrWhiteSpace(name) ? "알 수 없는 유물" : name;
    }

    private string EffectOf(string id)
    {
        string effect = Find(id)?.EffectText;
        return string.IsNullOrWhiteSpace(effect) ? "효과 정보 없음" : effect;
    }

    public string Description()
    {
        string oldId = Move.Removed.RelicId;
        string newId = Incoming?.RelicId;
        return $"{NameOf(oldId)} 반환 {Move.Refund} 에테르 · {EffectOf(oldId)}\n"
            + $"신규 {NameOf(newId)} 구매 {_price} 에테르 · {EffectOf(newId)}\n"
            + Settlement() + Changes() + DescribeAmplification() + "\n" + Synergy.Describe();
    }

    private string Settlement()
    {
        int cost = _price - Move.Refund;
        if (Missing > 0)
        {
            return $"필요 {cost} 에테르 · 보유 {_ether} · {Missing} 에테르 부족";
        }
        string change = cost < 0 ? $"순증 {Balance - _ether}" : $"순소비 {cost}";
        return $"{change} 에테르 · 잔액 {Balance}" + (Overflow > 0 ? $" · 초과 {Overflow}" : "");
    }

    private string Changes()
    {
        var before = Move.Before;
        var after = Move.After;
        var changes = new List<string>();
        void Compare(string label, decimal from, decimal to, string format)
        {
            if (from != to)
            {
                changes.Add($"{label} {from.ToString(format)} → {to.ToString(format)}");
            }
        }

        Compare("성공 보정", before.SuccessAdd, after.SuccessAdd, "0.##%");
        Compare("대성공 보정", before.GreatSuccessAdd, after.GreatSuccessAdd, "0.##%");
        Compare("파괴 감소", before.BreakReduction, after.BreakReduction, "0.##%");
        Compare("파괴 가산", before.Get("break_rate_add"), after.Get("break_rate_add"), "0.##%p");
        Compare("미끄러짐 감소", before.Get("slip_reduction"), after.Get("slip_reduction"), "0.##%");
        Compare("대실패 감소", before.Get("great_fail_reduction"), after.Get("great_fail_reduction"), "0.##%");
        Compare("하락 방지", before.Get("drop_protection_chance"), after.Get("drop_protection_chance"), "0.##%");
        Compare("보호 횟수", before.ProtectionUses, after.ProtectionUses, "0");
        Compare("추가 강화", before.AdditionalLevel, after.AdditionalLevel, "0");
        Compare("강화 비용", before.CostMultiplier, after.CostMultiplier, "×0.####");
        Compare("판매가", before.SaleMultiplier, after.SaleMultiplier, "×0.####");
        Compare("추가 판매 보상 확률", before.Get("sale_extra_chance"), after.Get("sale_extra_chance"), "0.##%");
        Compare("추가 에테르", before.Get("extra_ether"), after.Get("extra_ether"), "0");
        if (Move.LostGrowthBonus > 0)
        {
            changes.Add($"성장 손실 {Move.LostGrowthBonus:0.##%}p");
        }
        return changes.Count > 0 ? "\n" + string.Join(" · ", changes) : "";
    }

    public string DescribeAmplification()
    {
        var retained = Move.Before.Slots.Join(Move.After.Slots, old => old.RelicId, next => next.RelicId,
            (old, next) => new { old.RelicId, Before = old.Multiplier ?? 1m, After = next.Multiplier ?? 1m });
        var changes = retained.Where(item => item.Before != item.After)
            .Select(item => $"{NameOf(item.RelicId)} ×{item.Before:0.##} → ×{item.After:0.##}").ToArray();
        return changes.Length > 0 ? "\n인접 증폭 " + string.Join(", ", changes) : "";
    }

    // 같은 배치라도 사용 횟수와 성장, 증폭이 바뀌면 반환액이나 교체 효과가 달라진다.
    public bool Matches(UserRelicDto[] current, int ether, string offeredId)
    {
        if (Incoming?.RelicId != offeredId)
        {
            return false;
        }
        return ether == _ether && current.Select(PreviewState).SequenceEqual(Move.Before.Slots.Select(PreviewState));
    }

    private static (int, string, string, int, int, int, decimal?) PreviewState(UserRelicDto item)
    {
        return (item.SlotIndex, item.InstanceId, item.RelicId, item.PurchasePrice,
            item.ConsumedUses, item.GrowthCount, item.Multiplier);
    }
}
