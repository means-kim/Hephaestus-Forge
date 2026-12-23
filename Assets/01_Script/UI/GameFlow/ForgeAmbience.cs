using UnityEngine;

// 음악 레이어와 무관하게 환경음 루프만 교차 감쇠한다.
public sealed class ForgeAmbience
{
    private readonly AudioSource[] _loops = new AudioSource[3];
    private readonly float[] _levels = new float[3];
    private AudioSource _shots;
    private int _target = -1;

    public static int Slot(int stage) => stage switch
    {
        4 or 6 or 7 => 2,
        5 => 1,
        1 or 2 or 3 => 0,
        _ => -1
    };

    private static AudioSource CreateSource(GameObject host)
    {
        var source = host.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0;
        return source;
    }

    public void Show(GameObject host, int stage, bool animate, float gain,
        AudioClip fire, AudioClip lava, AudioClip sanctum)
    {
        _target = Slot(stage);
        var clip = _target switch { 0 => fire, 1 => lava, 2 => sanctum, _ => null };
        if (!animate && _shots != null)
        {
            _shots.Stop();
        }
        if (clip == null || gain <= 0)
        {
            _target = -1;
        }
        else
        {
            var source = _loops[_target];
            if (source == null)
            {
                source = _loops[_target] = CreateSource(host);
                source.loop = true;
            }
            if (source.clip != clip)
            {
                source.volume = 0;
                source.clip = clip;
                AudioChannelView.Match(source);
                source.Play();
            }
        }
        Advance(animate ? 0 : 1, gain);
    }

    public void Advance(float delta, float gain)
    {
        for (int i = 0; i < _loops.Length; i++)
        {
            var source = _loops[i];
            if (source == null || source.clip == null)
            {
                continue;
            }
            _levels[i] = Mathf.MoveTowards(_levels[i], i == _target ? 1 : 0, delta / 0.72f);
            source.volume = _levels[i] * gain;
            if (i != _target && _levels[i] == 0)
            {
                source.Stop();
                source.clip = null;
            }
        }
        if (_shots != null)
        {
            _shots.volume = gain;
        }
    }

    public void Play(GameObject host, AudioClip clip, float gain)
    {
        if (clip == null || gain <= 0)
        {
            return;
        }
        if (_shots == null)
        {
            _shots = CreateSource(host);
        }
        _shots.volume = gain;
        // 단발음도 음원 이름으로 환경음 설정을 따르게 한다.
        _shots.clip = clip;
        AudioChannelView.Match(_shots);
        _shots.PlayOneShot(clip);
    }

    public void Stop()
    {
        _target = -1;
        Advance(1, 0);
        if (_shots != null)
        {
            _shots.Stop();
        }
    }
}
