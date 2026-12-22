using System.Collections.Generic;
using System.Linq;

// 서버 미리보기의 단계별 확률을 상세 화면의 줄로 바꾼다.
public class ProbabilityBreakdown
{
    private const string FinalStage = "final";

    // B02가 만료됐으면 서버가 함께 보낸 B02 제외 확률을 쓴다.
    public ProbabilityBreakdown(EnhancePreviewDto preview, bool isTimerExpired)
    {
        EnhanceOddsDto odds = isTimerExpired && preview.WithoutTimed != null ? preview.WithoutTimed : preview;
        Final = new EnhanceProbabilityRow(FinalStage, odds.Probabilities);
        Rows = odds.Steps.Select(step => new EnhanceProbabilityRow(step.Stage, step)).Append(Final).ToList();
    }

    public EnhanceProbabilityRow Final { get; }

    // 기본, 유물, 시너지, 버프를 차례로 더한 확률과 최종 확률
    public IReadOnlyList<EnhanceProbabilityRow> Rows { get; }
}
