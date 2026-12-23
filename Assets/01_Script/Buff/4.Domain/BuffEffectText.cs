// 기획 수치를 툴팁의 효과 설명으로 바꾼다.
public static class BuffEffectText
{
    // 파괴 버프와 시너지 일회성 효과의 effect_type을 함께 받는다. 모르는 종류는 빈 글자다.
    public static string Get(string effectType, decimal value)
    {
        return effectType switch
        {
            "success_add" => $"강화 성공 확률이 {value * 100:0.##}%p 증가합니다.",
            "great_success_add" => $"대성공 확률이 {value * 100:0.##}%p 증가합니다.",
            "break_reduction" => $"파괴 확률이 {value * 100:0.##}% 감소합니다.",
            "slip_great_fail_reduction" => $"미끄러짐과 대실패 확률이 {value * 100:0.##}% 감소합니다.",
            "guaranteed_success" => "일반 강화가 반드시 성공합니다.",
            "great_success_level_add" => $"대성공 시 추가로 {value:0}단계 상승합니다.",
            "success_level_add" => $"일반 강화 성공 시 추가로 {value:0}단계 상승합니다.",
            "drop_protection" => "미끄러짐과 대실패의 단계 하락을 막습니다.",
            "next_great_success_bonus" => $"다음 강화의 대성공 확률이 {value * 100:0.##}%p 증가합니다.",
            "next_free_enhance" => "다음 강화 1회가 무료입니다.",
            "next_success_bonus" => $"다음 강화의 성공 확률이 {value * 100:0.##}%p 증가합니다.",
            "guaranteed_great_success" => "계승 장비의 다음 강화가 반드시 대성공합니다.",
            _ => ""
        };
    }
}
