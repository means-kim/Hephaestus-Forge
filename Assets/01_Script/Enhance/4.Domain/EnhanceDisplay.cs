// 강화 화면 한 번을 그릴 때 필요한 값
public class EnhanceDisplay
{
    public EnhanceDisplay(EnhanceState state, EnhanceStateDto data, ProbabilityBreakdown breakdown)
    {
        State = state;
        Combo = data.Combo;
        TargetLevel = data.IsTargetEnabled ? data.TargetLevel : null;
        Preview = data.Preview;
        Breakdown = breakdown;
    }

    public EnhanceState State { get; }

    public int Combo { get; }

    // 목표를 껐으면 null이다.
    public int? TargetLevel { get; }

    // 활성 장비가 없거나 회차가 끝났으면 null이다.
    public EnhancePreviewDto Preview { get; }

    // Preview가 null이면 이것도 null이다.
    public ProbabilityBreakdown Breakdown { get; }
}
