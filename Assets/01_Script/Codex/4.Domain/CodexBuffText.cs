using System.Text.Json;

// 등록한 버프의 분류·효과·발동과 종료 조건·최종 강화 적용 여부를 도감 상세 문장으로 바꾼다.
public static class CodexBuffText
{
    public static string Describe(JsonElement source)
    {
        string kind = Text(source, "category") switch
        {
            "basic" => "기본 축복",
            "enhanced" => "강화 축복",
            "special" => "특수 축복",
            _ => null
        };
        string condition = Condition(Text(source, "effect_type"));
        if (kind == null || condition == null)
        {
            return null;
        }

        bool final = source.TryGetProperty("applies_final", out var value) && value.GetBoolean();
        return $"{kind} · +99 최종 강화 {(final ? "적용" : "미적용")}\n{Text(source, "description")}\n{condition}";
    }

    private static string Condition(string effectType)
    {
        return effectType switch
        {
            "success_add" or "break_reduction" or "guaranteed_success" =>
                "발동 · 효과가 적용된 강화마다 1회 사용\n종료 · 횟수를 모두 사용",
            "great_success_add" => "발동 · 지속 시간 동안의 일반 강화\n종료 · 지속 시간 만료",
            "slip_great_fail_reduction" =>
                "발동 · 함께 받은 장비의 일반 강화\n종료 · 그 장비를 판매·보관·교체하거나 파괴",
            "great_success_level_add" => "발동 · 대성공할 때만 1회 사용\n종료 · 횟수를 모두 사용",
            "success_level_add" =>
                "발동 · 함께 받은 장비의 일반 성공\n종료 · 목표 단계 도달, 또는 그 장비를 판매·보관·교체하거나 파괴",
            "drop_protection" => "발동 · 단계 하락을 실제로 막을 때만 1회 사용\n종료 · 횟수를 모두 사용",
            _ => null
        };
    }

    private static string Text(JsonElement source, string key)
    {
        return source.TryGetProperty(key, out var value) ? value.GetString() : null;
    }
}
