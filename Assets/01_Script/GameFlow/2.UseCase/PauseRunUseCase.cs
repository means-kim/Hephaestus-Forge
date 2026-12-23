using System;
using Cysharp.Threading.Tasks;

public class PauseRunUseCase
{
    private readonly PauseRunManager _pause;
    private readonly Func<bool>[] _dismiss;

    public PauseRunUseCase(PauseRunManager pause, Func<bool> confirmation, Func<bool> detail, Func<bool> menu)
    {
        _pause = pause;
        _dismiss = new[] { confirmation, detail, menu };
    }

    public event Action Changed
    {
        add => _pause.Changed += value;
        remove => _pause.Changed -= value;
    }

    public event Action CancelPendingInput
    {
        add => _pause.CancelPendingInput += value;
        remove => _pause.CancelPendingInput -= value;
    }

    public PauseState State => _pause.State;
    public bool Available => _pause.Available;
    public void Pause() => _pause.Pause();
    public void Continue() => _pause.Continue();
    public void EndScene() => _pause.EndScene();
    public UniTask SaveAndLeaveAsync() => _pause.SaveAndLeaveAsync();
    public void WarnLoss() => _pause.WarnLoss();
    public void CancelLoss() => _pause.CancelLoss();
    public void AcceptLoss() => _pause.AcceptLoss();

    public void Escape()
    {
        if (!Available)
        {
            return;
        }
        if (State == PauseState.ConfirmLoss)
        {
            CancelLoss();
            return;
        }
        if (State != PauseState.Playing)
        {
            Continue();
            return;
        }

        foreach (var dismiss in _dismiss)
        {
            if (dismiss())
            {
                return;
            }
        }
        _pause.Pause(true);
    }
}
