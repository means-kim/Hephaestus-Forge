using System;
using Cysharp.Threading.Tasks;

public class PauseRunUseCase
{
    private readonly PauseRunManager _pause;
    private readonly Func<bool> _confirmation;
    private readonly Func<bool> _detail;
    private readonly Func<bool> _menu;

    public PauseRunUseCase(PauseRunManager pause, Func<bool> confirmation, Func<bool> detail, Func<bool> menu)
    {
        _pause = pause;
        _confirmation = confirmation;
        _detail = detail;
        _menu = menu;
        _pause.CancelPendingInput += CancelConfirmation;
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
    public void EndScene()
    {
        _pause.CancelPendingInput -= CancelConfirmation;
        _pause.EndScene();
    }

    // 활성 장비 판매도 공용 확인창을 쓴다. 탭 이탈은 상세와 메뉴까지 닫지 않는다.
    private void CancelConfirmation() => _confirmation?.Invoke();

    public UniTask SaveAndLeaveAsync() => _pause.SaveAndLeaveAsync();
    public void WarnLoss() => _pause.WarnLoss();
    public void CancelLoss() => _pause.CancelLoss();
    public void AcceptLoss() => _pause.AcceptLoss();

    public void Escape()
    {
        // 통신 안내가 가장 위에 있다. 그 뒤에 가려진 창을 ESC로 닫지 않는다.
        if (!Available || _pause.Requesting)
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

        if (_confirmation?.Invoke() == true || _detail?.Invoke() == true)
        {
            return;
        }
        if (_menu?.Invoke() == true)
        {
            return;
        }
        _pause.Pause(true);
    }
}
