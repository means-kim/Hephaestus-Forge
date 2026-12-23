// 게임 RPC가 돌려주는 오류 코드 (API-01 §8)
public static class RpcErrorCode
{
    public const string AuthRequired = "AUTH_REQUIRED";
    public const string SessionReplaced = "SESSION_REPLACED";
    public const string InvalidRequest = "INVALID_REQUEST";
    public const string VersionConflict = "VERSION_CONFLICT";
    public const string RequestConflict = "REQUEST_CONFLICT";
    public const string InsufficientGold = "INSUFFICIENT_GOLD";
    public const string InsufficientEther = "INSUFFICIENT_ETHER";
    public const string InvalidEquipment = "INVALID_EQUIPMENT";
    public const string InvalidRelic = "INVALID_RELIC";
    public const string InventoryFull = "INVENTORY_FULL";
    public const string InvalidGameState = "INVALID_GAME_STATE";
    public const string ShopChanged = "SHOP_CHANGED";
    public const string EnhanceCooldown = "ENHANCE_COOLDOWN";
    public const string AccessDenied = "ACCESS_DENIED";

    // 저장이 손상됐다. load_game만 직전 백업으로 복구할 수 있다.
    public const string SaveFailed = "SAVE_FAILED";

    // 화면이 서버 상태와 어긋났다는 뜻의 거절인지 확인한다.
    public static bool NeedsReload(string errorCode)
    {
        return errorCode switch
        {
            VersionConflict => true,
            RequestConflict => true,
            InvalidEquipment => true,
            InvalidRelic => true,
            InvalidGameState => true,
            ShopChanged => true,
            SaveFailed => true,
            _ => false
        };
    }
}
