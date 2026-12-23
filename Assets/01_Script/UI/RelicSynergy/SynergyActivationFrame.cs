using UnityEngine;

public readonly struct SynergyActivationFrame
{
    public float Overlay { get; }
    public float Glow { get; }
    public float Wave { get; }
    public float Title { get; }
    public bool AccentStarted { get; }
    public bool AccentFinished { get; }
    public float SealPulse { get; }

    public SynergyActivationFrame(float elapsed, float duration)
    {
        // 원본 §15.5의 1.5초 기준 시점을 이전 회차 완성과 재활성화에도 비례 적용한다.
        float time = duration > 0f ? Mathf.Clamp01(elapsed / duration) * 1.5f : 1.5f;
        float fade = 1f - Mathf.InverseLerp(1.1f, 1.35f, time);
        Overlay = Mathf.InverseLerp(0f, 0.15f, time) * (1f - Mathf.InverseLerp(1.35f, 1.5f, time));
        Glow = Mathf.InverseLerp(0.15f, 0.35f, time) * fade;
        Wave = Mathf.InverseLerp(0.35f, 1.1f, time);
        Title = Mathf.InverseLerp(0.45f, 0.75f, time) * fade;
        AccentStarted = time >= 0.55f;
        AccentFinished = time >= 1.1f;
        SealPulse = AccentStarted && !AccentFinished
            ? Mathf.Sin(Mathf.PI * Mathf.InverseLerp(0.55f, 1.1f, time))
            : 0f;
    }
}
