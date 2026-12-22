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
}
