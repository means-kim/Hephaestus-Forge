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
    public void Stop()
    {
        if (_music != null)
        {
            _music.Stop();
        }
    }
}
