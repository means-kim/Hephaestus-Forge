using System;

// 활성 장비가 슬롯으로 이동하는 구간별 진행도(보관함 원문 §12.3, §12.5). 모루 위 낙하는 장비 연출이 맡는다.
public static class StorageMotion
{
    private const float ArriveTime = 0.15f;
    private const float BurstStart = 0.05f;

    public static float Outgoing(float time)
    {
        float t = Progress(time, 0, ArriveTime);
        return t * t * (3 - (2 * t));
    }

    // 이동 중 등급 색상 입자가 퍼지는 비율
    public static float Burst(float time) => Progress(time, BurstStart, ArriveTime);

    private static float Progress(float time, float start, float end)
    {
        return Math.Min(1, Math.Max(0, (time - start) / (end - start)));
    }
}
