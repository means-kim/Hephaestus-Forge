using UnityEngine;

public sealed class ForgeMusicView : MonoBehaviour
{
    [Tooltip("1단계 리라부터 순서대로 배치한 전용 AudioSource. 없는 단계는 비워 둡니다.")]
    [SerializeField] private AudioSource[] _layers = new AudioSource[ForgeMusicMix.LayerCount];

    [SerializeField] private AudioClip _fireLoop;
    [SerializeField] private AudioClip _ember;
    [SerializeField] private AudioClip _bellows;
    [SerializeField] private AudioClip _lavaLoop;
    [SerializeField] private AudioClip _cool;
    [SerializeField] private AudioClip _chain;
    [SerializeField] private AudioClip _sanctumLoop;
    [SerializeField] private AudioClip _quench;
    [SerializeField] private AudioClip _upgrade;

    private readonly ForgeAmbience _ambience = new();
    private readonly ContentSoundPlayer _growth = new();
    private readonly ForgeMusicMix _mix = new();
    private readonly AudioSource[] _playing = new AudioSource[ForgeMusicMix.LayerCount];
    private readonly AudioClip[] _clips = new AudioClip[ForgeMusicMix.LayerCount];
    private readonly float[] _volumes = new float[ForgeMusicMix.LayerCount];
    private GetForgeStageUseCase _stages;
    private LeaveRunUseCase _leave;
    private int _stage;
    private float _gain = 1;
    private bool _paused;
    private AudioDuckMix _ducks;
    private AudioLowPass _lowPass;
    private float _ambienceLevel;

    private AudioDuckMix Ducks
    {
        get
        {
            if (_ducks == null)
            {
                var settings = AudioMixSettings.Load();
                _ambienceLevel = settings.Ambience;
                _lowPass = new AudioLowPass(settings.PauseCutoffHz, settings.DuckSeconds);
                _ducks = new AudioDuckMix(settings.Ducks, settings.DuckSeconds);
            }
            return _ducks;
        }
    }

    public float MusicDuck => Ducks.Music;
    private float MusicGain => _gain * Ducks.Music;
    private float AmbienceGain => _gain * Ducks.Ambience * _ambienceLevel;

    private void Awake()
    {
        foreach (var source in _layers)
        {
            if (source != null)
            {
                source.playOnAwake = false;
                source.Stop();
            }
        }
    }

    public void Initialize(GetForgeStageUseCase stages, LeaveRunUseCase leave)
    {
        if (_stages == stages && _leave == leave)
        {
            return;
        }
        Stop();
        Disconnect();
        _stages = stages;
        _leave = leave;
        _stages.Changed += ShowStage;
        _leave.Left += Stop;
    }

    private void OnDestroy() => Disconnect();

    private void Disconnect()
    {
        if (_stages != null)
        {
            _stages.Changed -= ShowStage;
            _leave.Left -= Stop;
        }
    }

    private void OnEnable()
    {
        Ducks.Snap();
        _lowPass.Snap(_paused);
        if (_stage > 0)
        {
            ShowStage(_stage, false);
        }
    }

    private void ShowStage(int stage, bool animate)
    {
        bool grew = animate && _stage > 0 && stage > _stage;
        _stage = stage;
        if (!isActiveAndEnabled)
        {
            return;
        }
        ShowAmbience(animate);
        if (grew && stage < 8)
        {
            PlayGrowth();
            Duck(AudioDuckCause.Growth);
            if (stage == 2)
            {
                PlayEmber();
            }
            else if (stage == 3)
            {
                PlayBellows();
            }
        }
        if (_mix.Show(stage, animate))
        {
            ScheduleLoops();
        }
        ApplyVolumes();
    }

    private void ShowAmbience(bool animate)
    {
        _ambience.Show(gameObject, _stage, animate, AmbienceGain, _fireLoop, _lavaLoop, _sanctumLoop);
    }

    // 실제 동작을 시작한 화면에서 한 번만 호출한다.
    public void PlayEmber() => PlayCue(_ember);
    public void PlayBellows() => PlayCue(_bellows);
    public void PlayCool() => PlayCue(_cool);
    public void PlayChain() => PlayCue(_chain);
    public void PlayQuench() => PlayCue(_quench);

    // 성장음은 효과음 설정을 따르므로 환경음 소스와 나눈다.
    private void PlayGrowth()
    {
        if (_gain > 0)
        {
            _growth.Play(this, _upgrade);
        }
    }

    // 단발 환경음을 낼 수 있는 단계. 화면이 꺼졌거나 최종 도전처럼 무음이면 0이다.
    public int CueStage => isActiveAndEnabled && _gain > 0 ? _stage : 0;
    public bool IsPaused => _paused;

    private void PlayCue(AudioClip clip)
    {
        if (_stage > 0 && _stage < 8 && isActiveAndEnabled)
        {
            _ambience.Play(gameObject, clip, AmbienceGain);
        }
    }

    private void ScheduleLoops()
    {
        int count = Mathf.Min(_layers.Length, _clips.Length);
        for (int i = 0; i < count; i++)
        {
            var source = _layers[i];
            _clips[i] = source != null && source.isActiveAndEnabled ? source.clip : null;
        }

        // 아직 안 들리는 악기도 같은 시각에 시작해 성장 시 박자를 유지한다.
        double start = AudioSettings.dspTime + 0.1;
        for (int slot = 0; slot < count; slot++)
        {
            if (!ForgeMusicMix.FirstClip(_clips, slot))
            {
                continue;
            }
            var source = _layers[slot];
            _playing[slot] = source;
            _volumes[slot] = source.volume;
            source.loop = true;
            source.spatialBlend = 0;
            source.volume = 0;
            source.PlayScheduled(start);
        }
    }

    private void Update() => Advance(Time.unscaledDeltaTime);

    private void Advance(float delta)
    {
        float music = Ducks.Music;
        Ducks.Advance(delta);
        _lowPass.Advance(_paused, delta);
        _ambience.Advance(delta, AmbienceGain);
        if (_mix.IsFading)
        {
            _mix.Advance(delta);
        }
        else if (music == Ducks.Music)
        {
            return;
        }
        ApplyVolumes();
    }

    public void SetGain(float gain)
    {
        if (_gain == gain)
        {
            return;
        }
        bool muted = _gain == 0;
        _gain = Mathf.Clamp01(gain);
        if (_gain == 0)
        {
            _ambience.Stop();
        }
        else if (muted && _stage > 0 && isActiveAndEnabled)
        {
            ShowAmbience(false);
        }
        else
        {
            _ambience.Advance(0, AmbienceGain);
        }
        ApplyVolumes();
    }

    public void SetShopOpen(bool open) => Ducks.Hold(AudioDuckCause.Shop, open);

    public void SetPaused(bool paused)
    {
        Ducks.Hold(AudioDuckCause.Paused, paused);
        if (paused && !_paused)
        {
            _lowPass.Collect(gameObject);
        }
        _paused = paused;
    }

    // 연출이 시작될 때 한 번 부른다.
    public void Duck(AudioDuckCause cause) => Ducks.Pulse(cause);

    private void ApplyVolumes()
    {
        for (int i = 0; i < _playing.Length; i++)
        {
            if (_playing[i] != null)
            {
                _playing[i].volume = _volumes[i] * _mix.Level(i) * MusicGain;
            }
        }
    }

    public void Stop()
    {
        _stage = 0;
        _gain = 1;
        Ducks.Hold(AudioDuckCause.Shop, false);
        Ducks.ClearPulses();
        Ducks.Snap();
        StopLoops();
    }

    private void OnDisable() => StopLoops();

    private void StopLoops()
    {
        _ambience.Stop();
        _growth.Stop();
        _mix.Stop();
        for (int i = 0; i < _playing.Length; i++)
        {
            if (_playing[i] != null)
            {
                _playing[i].Stop();
                _playing[i].volume = _volumes[i];
            }
            _playing[i] = null;
            _clips[i] = null;
        }
    }
}
