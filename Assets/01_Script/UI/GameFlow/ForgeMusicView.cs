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

    private readonly ForgeMusicMix _mix = new();
    private readonly AudioSource[] _playing = new AudioSource[ForgeMusicMix.LayerCount];
    private readonly AudioClip[] _clips = new AudioClip[ForgeMusicMix.LayerCount];
    private readonly float[] _volumes = new float[ForgeMusicMix.LayerCount];
    private GetForgeStageUseCase _stages;
    private LeaveRunUseCase _leave;
    private int _stage;
    private float _gain = 1;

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
        _stage = stage;
        if (!isActiveAndEnabled)
        {
            return;
        }
        if (_mix.Show(stage, animate))
        {
            ScheduleLoops();
        }
        ApplyVolumes();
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
        _gain = Mathf.Clamp01(gain);
        ApplyVolumes();
    }

    private void ApplyVolumes()
    {
        for (int i = 0; i < _playing.Length; i++)
        {
            if (_playing[i] != null)
            {
                _playing[i].volume = _volumes[i] * _mix.Level(i) * _gain;
            }
        }
    }

    public void Stop()
    {
        _stage = 0;
        _gain = 1;
        StopLoops();
    }

    private void OnDisable() => StopLoops();

    private void StopLoops()
    {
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
