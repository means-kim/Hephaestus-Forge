using UnityEngine;

public sealed class ForgeMusicBinder : MonoBehaviour
{
    [SerializeField] private ForgeMusicView _music;

    public void Initialize(GetForgeStageUseCase stages, LeaveRunUseCase leave) =>
        _music.Initialize(stages, leave);

    public void EnterChallenge()
    {
        if (_music != null)
        {
            _music.SetGain(0);
        }
    }
    public void ReturnToForge()
    {
        if (_music != null)
        {
            _music.SetGain(1);
        }
    }
    public void SetPaused(bool paused)
    {
        if (_music != null)
        {
            _music.SetPaused(paused);
        }
    }
    // 대장간 음악이 꺼진 최종 도전도 같은 감쇠를 쓴다.
    public float MusicDuck => _music != null ? _music.MusicDuck : 1;

    public void Duck(AudioDuckCause cause)
    {
        if (_music != null)
        {
            _music.Duck(cause);
        }
    }
    public void Stop()
    {
        if (_music != null)
        {
            _music.Stop();
        }
    }
}
