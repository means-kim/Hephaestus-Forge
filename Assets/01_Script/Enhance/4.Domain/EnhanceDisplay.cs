// 강화 화면 한 번을 그릴 때 필요한 값
public class EnhanceDisplay
{
    public EnhanceDisplay(EnhanceState state, EnhanceStateDto data, ProbabilityBreakdown breakdown,
        long? gold = null, int comboTier = 0, bool previewPending = false)
    {
        State = state;
        Combo = data.Combo;
        ComboTier = comboTier;
        TargetLevel = data.IsTargetEnabled ? data.TargetLevel : null;
        PreviewPending = previewPending;
        Preview = previewPending ? null : data.Preview;
        Breakdown = breakdown;
        if (Preview == null)
        {
            return;
        }

        if (state == EnhanceState.TargetReached && Preview.IsFinal)
        {
            FinalEquipmentId = data.PausedEquipmentId == Preview.EquipmentId ? Preview.EquipmentId : null;
        }

        // 서버의 지불 가능 판정은 유지하고 부족액만 실제 잔액으로 표시한다.
        if (Preview.IsFree || Preview.IsAffordable)
        {
            return;
        }
        if (gold < Preview.Cost)
        {
            MissingGold = Preview.Cost - gold;
        }
    }

    public EnhanceState State { get; }

    public System.Guid? FinalEquipmentId { get; }

    public long? MissingGold { get; }

    public int Combo { get; }

    public int ComboTier { get; }

    public bool PreviewPending { get; }

    // 목표를 껐으면 null이다.
    public int? TargetLevel { get; }

    // 활성 장비가 없거나 회차가 끝났으면 null이다.
    public EnhancePreviewDto Preview { get; }

    // Preview가 null이면 이것도 null이다.
    public ProbabilityBreakdown Breakdown { get; }
}
