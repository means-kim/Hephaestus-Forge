// 120fps에서 0.5초가 61프레임으로 늘지 않도록 누적한 뒤 표시와 비교에만 float를 쓴다.
public struct EquipmentEffectClock
{
    private double _elapsed;

    public float Elapsed => (float)_elapsed;

    public void Advance(float delta) => _elapsed += delta;
}
