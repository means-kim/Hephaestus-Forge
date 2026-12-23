using UnityEngine;

// 강화 연출과 시간 흐름을 대장간 단발 환경음에 연결한다. ForgeMusicView와 같은 오브젝트에 붙인다.
public sealed class ForgeCueBinder : MonoBehaviour
{
    // 멈췄다 돌아온 프레임에 밀린 소리가 한꺼번에 울리지 않게 한다.
    private const float MaxDelta = 0.1f;

    [SerializeField] private ForgeCueTiming _timing = new();

    private WatchForgeCueUseCase _cues;
    private ForgeMusicView _music;
    private ForgeCueClock _clock;

    public void Initialize(WatchForgeCueUseCase cues)
    {
        Disconnect();
        _music = GetComponent<ForgeMusicView>();
        _clock = new ForgeCueClock(_timing, () => Random.value);
        _cues = cues;
        _cues.Struck += Strike;
        _cues.Quenched += Quench;
    }

    private void Update()
    {
        if (_clock == null)
        {
            return;
        }
        _clock.Enter(_music.CueStage);
        // 일시정지와 백그라운드에서는 남은 시간을 그대로 둔다.
        if (_music.IsPaused || !Application.isFocused)
        {
            return;
        }
        Play(_clock.Advance(Mathf.Min(Time.unscaledDeltaTime, MaxDelta)));
    }

    private void Play(ForgeCue cues)
    {
        if ((cues & ForgeCue.Ember) != 0)
        {
            _music.PlayEmber();
        }
        if ((cues & ForgeCue.Cool) != 0)
        {
            _music.PlayCool();
        }
        if ((cues & ForgeCue.Chain) != 0)
        {
            _music.PlayChain();
        }
    }

    // 성장은 결과 공개보다 먼저 반영되므로, 성장 풀무가 울린 타격은 새 단계의 첫 타격이 된다.
    private void Strike()
    {
        _clock.Enter(_music.CueStage);
        if (_clock.Strike())
        {
            _music.PlayBellows();
        }
    }

    private void Quench() => _music.PlayQuench();

    private void OnDestroy() => Disconnect();

    private void Disconnect()
    {
        if (_cues != null)
        {
            _cues.Struck -= Strike;
            _cues.Quenched -= Quench;
        }
    }
}
