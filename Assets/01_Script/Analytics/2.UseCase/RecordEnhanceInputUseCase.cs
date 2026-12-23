using System;

// 강화 입력의 수단과 간격, 막힌 이유를 남긴다. EnhanceUseCase가 같은 입력을 처리하기 전에 부른다.
public class RecordEnhanceInputUseCase
{
    private readonly AnalyticsEventManager _eventManager;
    private readonly RunManager _runManager;
    private readonly EnhanceManager _enhanceManager;
    private readonly Func<double> _getNowMs;
    private double? _previousMs;

    public RecordEnhanceInputUseCase(
        AnalyticsEventManager eventManager, RunManager runManager, EnhanceManager enhanceManager, Func<double> getNowMs)
    {
        _eventManager = eventManager;
        _runManager = runManager;
        _enhanceManager = enhanceManager;
        _getNowMs = getNowMs;
        _runManager.Left += () => _previousMs = null;
        _eventManager.Discarded += () => _previousMs = null;
    }

    public void Execute(bool isKeyboard)
    {
        // 타이틀이나 클리어한 뒤의 클릭은 강화 입력이 아니다.
        if (!_runManager.IsPlaying || _enhanceManager.State == EnhanceState.Cleared)
        {
            return;
        }

        double nowMs = _getNowMs();
        var data = new AnalyticsEventDataDto { IntervalMs = (long?)(nowMs - _previousMs) };
        _previousMs = nowMs;
        _eventManager.Record(
            isKeyboard ? AnalyticsEventType.KeyboardEnhance : AnalyticsEventType.MouseEnhance, null, data, null);
        RecordBlock(_enhanceManager.Judge(false));
    }

    private void RecordBlock(EnhanceBlock block)
    {
        if (block == EnhanceBlock.None)
        {
            return;
        }

        string reason = block == EnhanceBlock.InsufficientGold ? "insufficient_gold" : GetReason(_enhanceManager.State);
        _eventManager.Record(AnalyticsEventType.EnhanceBlocked, null, new AnalyticsEventDataDto { Reason = reason }, null);
    }

    private static string GetReason(EnhanceState state)
    {
        return state switch
        {
            EnhanceState.Requesting => "requesting",
            EnhanceState.Animating => "presentation",
            EnhanceState.SpecialAnimating => "presentation",
            EnhanceState.Cooldown => "cooldown",
            EnhanceState.TargetReached => "target_reached",
            // 판매나 다른 요청 중이거나 강화할 장비가 없다.
            _ => "unavailable"
        };
    }
}
