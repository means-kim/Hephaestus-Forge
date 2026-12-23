using System;

// 접수 후 최소 간격과 응답·연출의 끝 중에서 늦은 시점에 다음 입력을 허용한다.
public static class EnhanceCooldownPolicy
{
    public static double GetRemainingMs(double acceptedMs, float inputCooldown, double nowMs)
    {
        // 초 단위 float를 먼저 밀리초로 바꿔 0.2초가 200ms를 미세하게 넘지 않게 한다.
        float intervalMs = inputCooldown * 1000f;
        return Math.Max(0, acceptedMs + intervalMs - nowMs);
    }
}
