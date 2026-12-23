// 클라이언트가 보낼 수 있는 이벤트. 서버의 _analytics_event_rule과 같아야 한다. 강화 결과 같은 서버 판정은 넣지 않는다.
public static class AnalyticsEventType
{
    public const string EnhanceBlocked = "enhance_blocked";
    public const string MouseEnhance = "mouse_enhance";
    public const string KeyboardEnhance = "keyboard_enhance";
    public const string FinalChargeStart = "final_charge_start";
    public const string FinalChargeCancel = "final_charge_cancel";
    public const string InventoryOpen = "inventory_open";
    public const string InventoryClose = "inventory_close";
    public const string ShopOpen = "shop_open";
    public const string ShopClose = "shop_close";
    public const string ShopExitWithoutPurchase = "shop_exit_without_purchase";
    public const string CodexOpen = "codex_open";
    public const string CodexClose = "codex_close";
    public const string CodexContentViewed = "codex_content_viewed";
    public const string TutorialStart = "tutorial_start";
    public const string TutorialStepShown = "tutorial_step_shown";
    public const string TutorialStepCompleted = "tutorial_step_completed";
    public const string TutorialSkip = "tutorial_skip";
    public const string TutorialCompleted = "tutorial_completed";
    public const string TutorialHelpOpen = "tutorial_help_open";
    public const string TutorialInvalidInput = "tutorial_invalid_input";
    public const string ScreenOpen = "screen_open";
    public const string ScreenClose = "screen_close";
    public const string ShortcutUsed = "shortcut_used";
    public const string InputBlocked = "input_blocked";
    public const string Pause = "pause";
    public const string Resume = "resume";
    public const string ReturnTitle = "return_title";
    public const string PresentationSkip = "presentation_skip";
    public const string BrowserInactive = "browser_inactive";
    public const string BrowserActive = "browser_active";
    public const string SessionRefreshed = "session_refreshed";
    public const string SaveVersionConflict = "save_version_conflict";
    public const string StateResynchronized = "state_resynchronized";
    public const string ConnectionLost = "connection_lost";
    public const string ConnectionRestored = "connection_restored";
    public const string NetworkRequest = "network_request";
    public const string GameError = "game_error";

    // 플레이어가 한 일이면 true, 통신과 오류처럼 저절로 생긴 기록이면 false다.
    public static bool IsAction(string eventType)
    {
        return eventType is not (SessionRefreshed or SaveVersionConflict or StateResynchronized
            or ConnectionLost or ConnectionRestored or NetworkRequest or GameError);
    }
}
