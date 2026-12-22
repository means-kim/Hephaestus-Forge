using System;

// 접수 후 최소 간격과 응답·연출의 끝 중에서 늦은 시점에 다음 입력을 허용한다.
public static class EnhanceCooldownPolicy
{
    public static double GetRemainingMs(double acceptedMs, float inputCooldown, double nowMs)
    {
        return Math.Max(0, acceptedMs + (inputCooldown * 1000d) - nowMs);
    }
}
