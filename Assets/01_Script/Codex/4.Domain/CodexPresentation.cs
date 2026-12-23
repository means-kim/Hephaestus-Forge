public class CodexPresentation
{
    private double? _lastVisible;
    private double _elapsed;

    public string[] RegisteredIds { get; set; }
    public string[] Categories { get; set; }
    public bool Complete { get; set; }
    public float Seconds { get; set; }
    public CodexGrowthDto Growth { get; set; }
    public bool Blocking => Complete || Categories.Length > 0;

    // 탭이 숨겨진 동안 프레임이 한 번도 오지 않아도 복귀 시 남은 구간을 재생한다.
    public float FractionAt(double now, bool visible)
    {
        if (visible && _lastVisible.HasValue)
        {
            _elapsed += System.Math.Max(0, now - _lastVisible.Value);
        }
        _lastVisible = visible ? now : null;
        return (float)(_elapsed / Seconds);
    }
}
