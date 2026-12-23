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
    private readonly ForgeMusicMix _mix = new();
    private readonly AudioSource[] _playing = new AudioSource[ForgeMusicMix.LayerCount];
    private readonly AudioClip[] _clips = new AudioClip[ForgeMusicMix.LayerCount];
    private readonly float[] _volumes = new float[ForgeMusicMix.LayerCount];
    private GetForgeStageUseCase _stages;
    private LeaveRunUseCase _leave;
    private int _stage;
    private float _gain = 1;
    private float _shopGain = 1;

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
            PlayCue(_upgrade);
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
        _ambience.Show(gameObject, _stage, animate, _gain, _fireLoop, _lavaLoop, _sanctumLoop);
    }

    // 실제 동작을 시작한 화면에서 한 번만 호출한다.
    public void PlayEmber() => PlayCue(_ember);
    public void PlayBellows() => PlayCue(_bellows);
    public void PlayCool() => PlayCue(_cool);
    public void PlayChain() => PlayCue(_chain);
    public void PlayQuench() => PlayCue(_quench);

    private void PlayCue(AudioClip clip)
    {
        if (_stage > 0 && _stage < 8 && isActiveAndEnabled)
        {
            _ambience.Play(gameObject, clip, _gain);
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

    private void Update()
    {
        _ambience.Advance(Time.unscaledDeltaTime, _gain);
        if (!_mix.IsFading)
        {
            return;
        }
        _mix.Advance(Time.unscaledDeltaTime);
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
            _ambience.Advance(0, _gain);
        }
        ApplyVolumes();
    }

    // 상점은 음악만 줄인다. 환경음과 게임 오버 페이드는 기존 gain을 유지한다.
    public void SetShopOpen(bool open)
    {
        _shopGain = open ? 0.5f : 1f;
        ApplyVolumes();
    }

    private void ApplyVolumes()
    {
        for (int i = 0; i < _playing.Length; i++)
        {
            if (_playing[i] != null)
            {
                _playing[i].volume = _volumes[i] * _mix.Level(i) * _gain * _shopGain;
            }
        }
    }

    public void Stop()
    {
        _stage = 0;
        _gain = 1;
        _shopGain = 1;
        StopLoops();
    }

    private void OnDisable() => StopLoops();

    private void StopLoops()
    {
        _ambience.Stop();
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
