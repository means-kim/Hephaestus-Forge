using UnityEngine;

// 망치질과 외형 전환을 대장간 환경음 단발에 연결한다. ForgeMusicView와 같은 오브젝트에 붙인다.
public sealed class ForgeCueBinder : MonoBehaviour
{
    private readonly ForgeStrikeRhythm _rhythm = new();
    private WatchForgeCueUseCase _cues;
    private ForgeMusicView _music;

    public void Initialize(WatchForgeCueUseCase cues)
    {
        Disconnect();
        _rhythm.Reset();
        _music = GetComponent<ForgeMusicView>();
        _cues = cues;
        _cues.Struck += Strike;
        _cues.Quenched += Quench;
    }

    private void Strike()
    {
        if (isActiveAndEnabled && _rhythm.Strike())
        {
            _music.PlayBellows();
        }
    }

    private void Quench() => _music.PlayQuench();

    private void Update()
    {
        // 탭 복귀 첫 프레임의 긴 경과량으로 연타를 끝내지 않는다.
        if (_rhythm.Advance(Mathf.Min(Time.unscaledDeltaTime, 0.1f)))
        {
            _music.PlayCool();
        }
    }

    private void OnDisable() => _rhythm.Reset();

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
