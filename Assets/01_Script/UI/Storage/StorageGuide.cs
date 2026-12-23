using System.Collections.Generic;
using System.Linq;

// 상세·만석 창에 보일 조작 방법과 버튼을 쓸 수 없는 이유
public static class StorageGuide
{
    private const string SwapBlocked = "교체 불가: 현재 장비가 최초 지급 단계보다 높고 +100 미만이어야 합니다.";
    private const string SwapNeedsOne = "교체 불가: 장비를 하나만 선택하세요.";
    private const string FinalOnly = "+99 장비는 일괄 판매할 수 없습니다. 하나만 선택해 판매하세요.";
    private const string SaleBlocked = "판매 불가: +100 장비는 판매할 수 없습니다.";
    private const string NoReward = "최초 지급 단계 그대로인 장비라 판매 보상이 없습니다.";

    public static string Detail(StorageViewModel view, int selected, SalePreview preview)
    {
        var lines = new List<string>();
        if (view.Slots.EmptyCount == view.Items.Count)
        {
            lines.Add("보관한 장비가 없습니다.");
        }
        AddSale(lines, preview);
        if (selected > 1)
        {
            lines.Add(SwapNeedsOne);
        }
        else if (selected == 1 && !view.Slots.CanStore)
        {
            lines.Add(SwapBlocked);
        }
        // +99를 이미 하나 골랐으면 판매할 수 있으므로 안내하지 않는다.
        bool choseFinal = preview != null && preview.Equipments.Any(item => item.Level == 99);
        if (!choseFinal && view.Items.Any(item => item?.Level == 99))
        {
            lines.Add(FinalOnly);
        }
        lines.Add("Tab·Esc 닫기");
        return string.Join("\n", lines);
    }

    public static string Full(StorageViewModel view, SalePreview preview)
    {
        var lines = new List<string>();
        AddSale(lines, preview);
        if (!view.Slots.CanStore)
        {
            lines.Add(SwapBlocked);
        }
        lines.Add("1~5 선택 · Esc 취소");
        return string.Join("\n", lines);
    }

    private static void AddSale(List<string> lines, SalePreview preview)
    {
        if (preview == null)
        {
            return;
        }
        if (preview.ConfirmLevel == SaleConfirmLevel.Blocked)
        {
            lines.Add(SaleBlocked);
        }
        else if (preview.Gold == 0 && preview.Ether == 0)
        {
            lines.Add(NoReward);
        }
    }
}
