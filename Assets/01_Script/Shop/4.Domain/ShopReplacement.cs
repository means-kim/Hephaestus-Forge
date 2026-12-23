using System;
using System.Collections.Generic;
using System.Linq;

public class ShopReplacement
{
    private readonly int _ether;
    private readonly IReadOnlyDictionary<string, RelicDto> _catalog;

    public ShopReplacement(RelicMovePreview move, int ether, int price, int limit,
        IReadOnlyDictionary<string, RelicDto> catalog = null)
    {
        _catalog = catalog;
        Move = move;
        _ether = ether;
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

    private string NameOf(string id)
    {
        RelicDto relic = null;
        _catalog?.TryGetValue(id, out relic);
        return string.IsNullOrWhiteSpace(relic?.Name) ? "알 수 없는 유물" : relic.Name;
    }

    public string Description()
    {
        return $"{NameOf(Move.Removed.RelicId)} 반환 {Move.Refund} · 잔액 {Balance} · 초과 {Overflow}\n"
            + $"성공 보정 {Move.Before.SuccessAdd:P1} → {Move.After.SuccessAdd:P1} · 성장 손실 {Move.LostGrowthBonus:P1}\n"
            + Synergy.Describe() + DescribeAmplification()
            + (Missing > 0 ? $"\n{Missing} 에테르 부족" : "");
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
        var incoming = Move.After.Slots.FirstOrDefault(item => item.SlotIndex == Move.Removed.SlotIndex);
        if (incoming?.RelicId != offeredId)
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
