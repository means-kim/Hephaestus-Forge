using UnityEngine;

public sealed class ForgeMusicBinder : MonoBehaviour
{
    [SerializeField] private ForgeMusicView _music;

    public void Initialize(GetForgeStageUseCase stages, LeaveRunUseCase leave) =>
        _music.Initialize(stages, leave);

    public void EnterChallenge() => _music.SetGain(0);
    public void ReturnToForge() => _music.SetGain(1);
    public void Stop() => _music.Stop();
}
