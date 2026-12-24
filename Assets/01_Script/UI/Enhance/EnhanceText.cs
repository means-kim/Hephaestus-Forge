using System.Linq;

// 강화 화면 문구
public static class EnhanceText
{
    private const string Header = "<b>구분<pos=22%>대성공<pos=36%>성공<pos=49%>실패<pos=61%>미끄러짐<pos=77%>대실패<pos=90%>파괴</b>";

    public static string GetCost(EnhancePreviewDto preview)
    {
        if (preview.IsFree)
        {
            return "강화 비용 무료";
        }

        return "강화 비용 " + GoldFormatter.Format(preview.Cost);
    }

    public static string GetProbabilities(EnhanceProbabilityRow row, bool isFinal)
    {
        return isFinal
            ? $"성공 {row.Success:0.#}%   파괴 {row.Destroy:0.#}%"
            : $"성공 {row.Success:0.#}%<pos=37%>대성공 {row.GreatSuccess:0.#}%<pos=71%>실패 {row.Failure:0.#}%\n" +
              $"미끄러짐 {row.Slip:0.#}%<pos=37%>대실패 {row.GreatFailure:0.#}%<pos=71%>파괴 {row.Destroy:0.#}%";
    }

    public static UnityEngine.Color32 ComboColor(int tier)
    {
        return tier switch
        {
            2 => new UnityEngine.Color32(255, 188, 114, 255),
            3 => new UnityEngine.Color32(255, 145, 46, 255),
            4 => new UnityEngine.Color32(255, 213, 74, 255),
            5 => new UnityEngine.Color32(255, 66, 66, 255),
            6 => new UnityEngine.Color32(255, 243, 196, 255),
            _ => new UnityEngine.Color32(255, 242, 216, 255)
        };
    }

    public static string GetCombo(int combo)
    {
        return combo > 0 ? $"{combo} COMBO" : "";
    }

    public static string GetTarget(int? level)
    {
        return level.HasValue ? $"목표 +{level}" : "목표 없음";
    }

    public static string GetBreakdown(ProbabilityBreakdown breakdown)
    {
        return $"{Header}\n{string.Join("\n", breakdown.Rows.Select(GetRow))}";
    }

    public static string GetResult(EnhancePresentationPlan plan)
    {
        if (plan.Protection != ProtectionKind.None)
        {
            return plan.Protection == ProtectionKind.DropReplacement ? $"파괴 방어 {GetDelta(plan)}" : "방어 성공";
        }

        return plan.ResultType switch
        {
            EnhanceResultType.GreatSuccess => $"대성공 {GetDelta(plan)}{GetRefund(plan.Result.RefundGold)}",
            EnhanceResultType.Success => $"성공 {GetDelta(plan)}",
            EnhanceResultType.Failure => "실패",
            EnhanceResultType.Slip => $"미끄러짐 {GetDelta(plan)}",
            EnhanceResultType.GreatFailure => $"대실패 {GetDelta(plan)}",
            _ => "파괴"
        };
    }

    // 무료 강화의 대성공은 돌려받는 골드가 없으므로 문구를 생략한다.
    private static string GetRefund(long gold)
    {
        return gold > 0 ? $"\n<size=60%>{GoldFormatter.Format(gold)} 반환</size>" : "";
    }

    private static string GetDelta(EnhancePresentationPlan plan)
    {
        return plan.Result.AppliedDelta.ToString("+0;-0;±0");
    }

    private static string GetRow(EnhanceProbabilityRow row)
    {
        return $"{GetStage(row.Stage)}<pos=22%>{row.GreatSuccess:0.0}<pos=36%>{row.Success:0.0}<pos=49%>{row.Failure:0.0}"
            + $"<pos=61%>{row.Slip:0.0}<pos=77%>{row.GreatFailure:0.0}<pos=90%>{row.Destroy:0.0}";
    }

    private static string GetStage(string stage)
    {
        return stage switch
        {
            "base" => "기본",
            "relic" => "유물",
            "synergy" => "시너지",
            "buff" => "버프",
            _ => "최종(%)"
        };
    }
}
