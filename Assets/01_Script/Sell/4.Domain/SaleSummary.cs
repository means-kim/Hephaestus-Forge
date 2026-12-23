using System;
using System.Collections.Generic;

// 판매 연출과 재화 알림에 쓸 값
public class SaleSummary
{
    public SaleSummary(SellResponseDto response, CurrencyBalance balance,
        IReadOnlyList<(Guid Id, int Slot)> selected = null)
    {
        Gold = response.TotalGold;
        Ether = response.TotalEther;
        IsStorage = response.SaleType is "stored" or "bulk";
        SoldSlots = MatchSlots(response.Sold, selected);
        HasNewEquipment = response.NewEquipmentId.HasValue;
        IsShopRefreshed = response.IsShopRefreshed;
        string reason = GetReason(response.SaleType);
        Changes = new[]
        {
            CreateChange("gold", reason, response.TotalGold, response.GoldOverflow, balance.Gold),
            CreateChange("ether", reason, response.TotalEther, response.EtherOverflow, balance.Ether)
        };
    }

    // 보관함은 최대 다섯 칸이다. 거래마다 해시 집합과 열거자를 만들지 않고 선택 순서로 대조한다.
    private static int[] MatchSlots(SoldItemDto[] sold, IReadOnlyList<(Guid Id, int Slot)> selected)
    {
        if (sold == null || selected == null)
        {
            return Array.Empty<int>();
        }

        int[] slots = Array.Empty<int>();
        int count = 0;
        for (int i = 0; i < selected.Count; i++)
        {
            var item = selected[i];
            foreach (SoldItemDto receipt in sold)
            {
                if (receipt.EquipmentId != item.Id)
                {
                    continue;
                }
                if (Array.IndexOf(slots, item.Slot, 0, count) < 0)
                {
                    if (count == 0)
                    {
                        slots = new int[selected.Count];
                    }
                    slots[count++] = item.Slot;
                }
                break;
            }
        }

        if (slots.Length != count)
        {
            Array.Resize(ref slots, count);
        }
        return slots;
    }

    public long Gold { get; }

    public int Ether { get; }

    public bool IsStorage { get; }

    public int[] SoldSlots { get; }

    // 금액 경계가 결정되기 전에는 최소 규모의 상한만 사용한다.
    public (int Coins, int Gems) ParticleLimits(int size = 1)
    {
        (int coins, int gems) = size switch
        {
            2 => (5, 2),
            3 => (8, 3),
            4 => (12, 4),
            5 => (16, 6),
            _ => (3, 1)
        };
        return (Gold > 0 ? coins : 0, Ether > 0 ? gems : 0);
    }

    public bool HasNewEquipment { get; }

    public bool IsShopRefreshed { get; }

    public CurrencyChangeDto[] Changes { get; }

    // 서버가 재화 원장에 남기는 원인과 같은 이름을 쓴다.
    private static string GetReason(string saleType)
    {
        return saleType switch
        {
            "auto" => "auto_sale",
            "bulk" => "bulk_sale",
            _ => "equipment_sale"
        };
    }

    private static CurrencyChangeDto CreateChange(string currency, string reason, long actual, long overflow, long current)
    {
        return new CurrencyChangeDto
        {
            Currency = currency,
            Reason = reason,
            Requested = actual + overflow,
            Actual = actual,
            Overflow = overflow,
            Previous = current - actual,
            Current = current
        };
    }
}
