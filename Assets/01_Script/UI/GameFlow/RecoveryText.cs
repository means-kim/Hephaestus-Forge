public static class RecoveryText
{
    public static string Advice(RecoveryDto state, string relicName)
    {
        var action = state.FirstAction;
        string slot = action?.SlotIndex is int i ? $"{i + 1}번 칸" : "";
        string target = slot == "" ? "현재 장비" : $"보관함 {slot} 장비";
        string cost = action?.EtherCost switch
        {
            int ether when ether < 0 => $" (에테르 {-ether}개 증가)",
            0 => " (에테르 소모 없음)",
            int ether => $" (에테르 {ether}개 소모)",
            _ => ""
        };
        string gain = action?.GoldGain switch
        {
            0 => " (무상 판매)",
            long gold when state.IsChance => $" (최대 +{GoldFormatter.Format(gold)})",
            long gold => $" (+{gold:N0} G)",
            _ => ""
        };
        string name = relicName ?? action?.RelicId;
        if (state.IsChance)
        {
            return ChanceAdvice(action, slot, name, cost, gain);
        }
        string replace = action?.ReplaceRelicSlot is int r ? $"유물 {r + 1}번 칸을 교체해 " : "";
        return action?.Type switch
        {
            RecoveryActionDto.StoreEquipment => $"현재 장비를 보관함 {slot}에 맡겨 보게.",
            RecoveryActionDto.SwapEquipment => $"보관함 {slot}의 장비로 바꿔 보게.",
            RecoveryActionDto.SellEquipment => $"{target}를 팔아 보게.{gain}",
            RecoveryActionDto.MoveRelic => $"{name}의 위치를 옮겨 보게.",
            RecoveryActionDto.PurchaseRelic => $"{replace}상점 {slot}의 {name} 구매를 검토해 보게.{cost}",
            RecoveryActionDto.RefreshShop => $"상점 상품을 갱신해 보게.{cost}",
            _ => "아직 방법이 있을지 모르네. 보관함과 상점을 살펴보게."
        };
    }

    // 안내 영역은 두 줄 높이다. 경고가 한 줄을 쓰므로 행동은 가장 긴 유물 이름도 한 줄에 들어가게 짧게 쓴다.
    private static string ChanceAdvice(RecoveryActionDto action, string slot, string name, string cost, string gain)
    {
        string warning = "확률에 따른 회생 · 보장은 없네.";
        string target = slot == "" ? "현재 장비" : $"보관함 {action.SlotIndex + 1}번 장비";
        string purchase = action?.ReplaceRelicSlot is int r ? $"유물 {r + 1}번 교체 구매" : "유물 구매";
        string shop = slot == "" ? "상점" : $"상점 {action.SlotIndex + 1}번";
        return action?.Type switch
        {
            RecoveryActionDto.StoreEquipment => $"{warning}\n현재 장비를 보관함 {slot}에 맡겨 보게.",
            RecoveryActionDto.SwapEquipment => $"{warning}\n보관함 {slot}의 장비로 바꿔 보게.",
            RecoveryActionDto.SellEquipment => $"{warning}\n{target}를 팔아 보게.{gain}",
            RecoveryActionDto.MoveRelic => $"{warning}\n{name}의 위치를 옮겨 보게.",
            RecoveryActionDto.PurchaseRelic => $"{warning} {purchase}\n{shop} {name}{cost}",
            RecoveryActionDto.RefreshShop => $"{warning}\n상점 상품을 갱신해 보게.{cost}",
            _ => $"{warning}\n보관함과 상점을 살펴보게."
        };
    }

    public static string Farewell(int bestLevel) => bestLevel switch
    {
        < 5 => "누구에게나 첫 망치질은 어려운 법일세.",
        < 15 => "제법 가능성이 보이는군. 다시 한번 두드려 보게.",
        < 30 => "강철을 다루는 법을 조금씩 알아가고 있군.",
        < 50 => "자네의 손은 이미 처음과는 달라졌을 걸세.",
        < 75 => "전설을 벼려낸 자가 이 정도로 물러서겠는가?",
        < 99 => "신의 영역까지 닿은 인간이라니, 정말 대단하군.",
        _ => "단 한 번의 망치질이 남았었지. 다음에는 어떤 결과가 기다리고 있을까?"
    };
}
