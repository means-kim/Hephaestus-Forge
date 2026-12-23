using System;

// 보관 0.2초와 교체 0.3초 안의 구간별 진행도를 계산한다(보관함 원문 §12.3, §12.5).
public static class StorageMotion
{
    public const float ArriveTime = 0.15f;
    public const float DropStart = 0.05f;
    public const float LandTime = 0.2f;
    private const float BounceEnd = 0.25f;
    private const float SwapEnd = 0.3f;

    // 기존 활성 장비가 모루에서 슬롯까지 이동한 비율
    public static float Outgoing(float time)
    {
        float t = Progress(time, 0, ArriveTime);
        return t * t * (3 - (2 * t));
    }

    // 꺼낸 장비의 높이. 1은 낙하 시작, 0은 모루이고 착지 뒤 살짝 튀어 오른다.
    public static float IncomingHeight(float time)
    {
        if (time < LandTime)
        {
            float t = Progress(time, DropStart, LandTime);
            return 1 - (t * t);
        }
        return 0.05f * (float)Math.Sin(Math.PI * Progress(time, LandTime, BounceEnd));
    }

    // 보관은 이동 중 등급 색상 입자를, 교체는 착지할 때 불꽃을 퍼뜨린다.
    public static float Burst(float time, bool swap)
    {
        return swap ? Progress(time, LandTime, SwapEnd) : Progress(time, DropStart, ArriveTime);
    }

    private static float Progress(float time, float start, float end)
    {
        return Math.Min(1, Math.Max(0, (time - start) / (end - start)));
    }
}
