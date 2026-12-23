using System;

// 판매와 유물 단축키를 쓴 것과, 요청이나 연출 때문에 막힌 것을 남긴다. 첫 강화 안내 중에 누른 것은 튜토리얼의 잘못된 입력으로 남긴다.
// 화면이 같은 입력을 처리하기 전에 부른다.
public class RecordShortcutUseCase
{
    private readonly AnalyticsEventManager _eventManager;
    private readonly RunManager _runManager;
    private readonly RequestStatusManager _requestStatusManager;
    private readonly SellManager _sellManager;
    private readonly TutorialManager _tutorialManager;
    private readonly Func<bool> _canToggleRelic;

    public RecordShortcutUseCase(
        AnalyticsEventManager eventManager, RunManager runManager, RequestStatusManager requestStatusManager,
        SellManager sellManager, TutorialManager tutorialManager = null, Func<bool> canToggleRelic = null)
    {
        _eventManager = eventManager;
        _runManager = runManager;
        _requestStatusManager = requestStatusManager;
        _sellManager = sellManager;
        _tutorialManager = tutorialManager;
        _canToggleRelic = canToggleRelic;
    }

    public void Execute(string shortcutId)
    {
        if (!_runManager.IsPlaying)
        {
            return;
        }

        if (_tutorialManager?.Mandatory == true)
        {
            var data = new AnalyticsEventDataDto { Reason = shortcutId };
            _eventManager.Record(AnalyticsEventType.TutorialInvalidInput, "T01", data, null);
            return;
        }

        // 보관함이 유물 관리를 막아도 판매 관리자만 보면 입력 가능한 상태일 수 있다.
        bool allowed = shortcutId == "relic" && _canToggleRelic != null ? _canToggleRelic() : _sellManager.CanSell;
        if (allowed)
        {
            _eventManager.Record(AnalyticsEventType.ShortcutUsed, shortcutId, null, null);
            return;
        }

        string reason = _requestStatusManager.Status == RequestStatus.Idle ? "unavailable" : "requesting";
        _eventManager.Record(AnalyticsEventType.InputBlocked, shortcutId, new AnalyticsEventDataDto { Reason = reason }, null);
    }
}
