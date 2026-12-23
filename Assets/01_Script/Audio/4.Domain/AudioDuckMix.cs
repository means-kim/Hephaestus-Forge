using System;
using System.Collections.Generic;

// 겹친 감쇠는 묶음별로 가장 큰 감소 하나만 쓴다. 하나가 끝나면 남은 이유로 다시 계산한다.
public sealed class AudioDuckMix
{
    private static readonly int CauseCount = Enum.GetValues(typeof(AudioDuckCause)).Length;

    private readonly IReadOnlyList<AudioDuckLevel> _levels;
    private readonly float _seconds;
    private readonly bool[] _held = new bool[CauseCount];
    private readonly float[] _pulses = new float[CauseCount];
    private readonly AudioFade _music = new();
    private readonly AudioFade _ambience = new();

    public AudioDuckMix(IReadOnlyList<AudioDuckLevel> levels, float seconds)
    {
        _levels = levels;
        _seconds = seconds;
    }

    public float Music => _music.Level;
    public float Ambience => _ambience.Level;

    // 상점과 일시정지처럼 끝나는 때를 아는 감쇠
    public void Hold(AudioDuckCause cause, bool active) => _held[(int)cause] = active;

    // 한 번 일어나는 연출. 전환 시간 동안 줄인 뒤 바로 되돌린다.
    public void Pulse(AudioDuckCause cause) => _pulses[(int)cause] = _seconds;

    public void ClearPulses() => Array.Clear(_pulses, 0, _pulses.Length);

    // 백그라운드에서 돌아온 긴 프레임은 연출이 끝나는 때마다 나눈다. 한 번에 넘기면 이미 끝난 연출까지 내려간다.
    public void Advance(float delta)
    {
        float step = UntilPulseEnds(delta);
        while (step < delta)
        {
            Step(step);
            delta -= step;
            step = UntilPulseEnds(delta);
        }
        Step(delta);
    }

    private float UntilPulseEnds(float delta)
    {
        foreach (float pulse in _pulses)
        {
            if (pulse > 0)
            {
                delta = Math.Min(delta, pulse);
            }
        }
        return delta;
    }

    private void Step(float delta)
    {
        float musicCut = 0;
        float ambienceCut = 0;
        foreach (var level in _levels)
        {
            int cause = (int)level.Cause;
            if (_held[cause] || _pulses[cause] > 0)
            {
                musicCut = Math.Max(musicCut, level.MusicCut);
                ambienceCut = Math.Max(ambienceCut, level.AmbienceCut);
            }
        }
        _music.Advance(1 - musicCut, delta, _seconds);
        _ambience.Advance(1 - ambienceCut, delta, _seconds);
        for (int i = 0; i < _pulses.Length; i++)
        {
            _pulses[i] = Math.Max(0, _pulses[i] - delta);
        }
    }

    // 화면이 꺼져 있던 동안의 전환과 연출은 건너뛰고 남은 상점·일시정지만 따른다.
    public void Snap()
    {
        ClearPulses();
        Advance(_seconds);
    }
}
