public class ShopNotice
{
    private long? _version;
    private long? _seen;

    public bool Badge { get; private set; }
    public bool Pulse { get; private set; }

    // 서버 스냅샷의 NEW는 바꾸지 않고 화면에서 본 버전만 기억한다.
    public bool Draw(long version, bool hasNew, bool visible)
    {
        bool unread = hasNew && _seen != version;
        Badge = unread && !visible;
        Pulse = Badge && version > _version;
        _version = version;
        if (unread && visible)
        {
            _seen = version;
            return true;
        }
        return false;
    }
}
