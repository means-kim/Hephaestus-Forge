using System;
using System.Collections.Generic;

// 단계 판정은 회차에서 받는다. 여기서는 해당 단계까지의 트랙 음량만 정한다.
public sealed class ForgeMusicMix
{
    public const int LayerCount = 8;
    private const float FadeSeconds = 0.72f;
    private readonly float[] _levels = new float[LayerCount];
    private int _stage;
    public bool IsFading { get; private set; }

    public float Level(int slot) => _levels[slot];

    // 처음 진입할 때만 재생 예약이 필요하다. 동기화와 성장 알림은 기존 루프를 유지한다.
    public bool Show(int stage, bool animate)
    {
        if (stage < 1 || stage > LayerCount)
        {
            throw new ArgumentOutOfRangeException(nameof(stage));
        }
        bool start = _stage == 0;
        if (_stage == stage && animate)
        {
            return false;
        }
        _stage = stage;
        IsFading = true;
        if (start || !animate)
        {
            Advance(FadeSeconds);
        }
        return start;
    }

    public void Advance(float seconds)
    {
        float step = Math.Max(0, seconds) / FadeSeconds;
        IsFading = false;
        for (int i = 0; i < LayerCount; i++)
        {
            _levels[i] = i < _stage ? Math.Min(1, _levels[i] + step) : Math.Max(0, _levels[i] - step);
            IsFading |= _levels[i] != (i < _stage ? 1 : 0);
        }
    }

    public void Stop()
    {
        _stage = 0;
        IsFading = false;
        Array.Clear(_levels, 0, LayerCount);
    }

    // 비어 있는 슬롯을 당겨 채우면 뒤 악기가 너무 일찍 들린다.
    public static IEnumerable<int> UniqueSlots<T>(IReadOnlyList<T> clips) where T : class
    {
        var seen = new HashSet<T>();
        for (int i = 0; i < Math.Min(clips.Count, LayerCount); i++)
        {
            if (clips[i] != null && seen.Add(clips[i]))
            {
                yield return i;
            }
        }
    }
}
