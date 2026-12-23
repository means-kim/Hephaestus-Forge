using UnityEngine;

// 외형 전환을 담금질 소리에 연결한다. ForgeMusicView와 같은 오브젝트에 붙인다.
public sealed class ForgeCueBinder : MonoBehaviour
{
    private WatchForgeCueUseCase _cues;
    private ForgeMusicView _music;

    public void Initialize(WatchForgeCueUseCase cues)
    {
        Disconnect();
        _music = GetComponent<ForgeMusicView>();
        _cues = cues;
        _cues.Quenched += Quench;
    }

    private void Quench() => _music.PlayQuench();

    private void OnDestroy() => Disconnect();

    private void Disconnect()
    {
        if (_cues != null)
        {
            _cues.Quenched -= Quench;
        }
    }
}
