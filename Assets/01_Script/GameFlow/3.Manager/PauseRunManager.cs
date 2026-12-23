using System;
using Cysharp.Threading.Tasks;

public class PauseRunManager
{
    private readonly RunManager _run;
    private readonly RequestStatusManager _requests;
    private readonly PlayTimeManager _time;
    private readonly Func<bool> _cancelHold;
    private IDisposable _input;
    private IDisposable _clock;
    private IDisposable _buff;
    private bool _away;
    private int _generation;

    public PauseRunManager(RunManager run, RequestStatusManager requests, PlayTimeManager time, Func<bool> cancelHold)
    {
        _run = run;
        _requests = requests;
        _time = time;
        _cancelHold = cancelHold;
        run.Left += Reset;
        run.Entered += Enter;
    }

    public event Action Changed;
    public event Action CancelPendingInput;
    public PauseState State { get; private set; }
    public bool Available => !_away && _run.IsPlaying;
    public bool Requesting => _requests.Status != RequestStatus.Idle || _run.IsSynchronizing;

    public void Pause(bool fromEscape = false)
    {
        if (!Available || State != PauseState.Playing)
        {
            return;
        }
        if (_requests.IsInputLocked)
        {
            return;
        }
        if (_cancelHold() && fromEscape)
        {
            return;
        }
        Freeze();
        Refresh();
    }

    public void SetAway(bool away)
    {
        if (_away == away)
        {
            return;
        }
        _away = away;
        if (!_run.IsPlaying)
        {
            return;
        }
        if (away)
        {
            // 확인창과 드래그는 사용자가 응답해야 풀리므로 대기 화면을 띄우기 전에 취소한다.
            CancelPendingInput?.Invoke();
            Enter();
        }
        else
        {
            Refresh();
        }
        Changed?.Invoke();
    }

    private void Enter()
    {
        if (!_away)
        {
            return;
        }
        _cancelHold();
        if (State == PauseState.Playing)
        {
            Freeze();
            Refresh();
        }
        if (State != PauseState.Saving)
        {
            _time.SaveOnTabExitAsync().Forget();
        }
    }

    private void Freeze()
    {
        _clock = _time.PauseClock();
        _buff = _time.PauseBuffs();
        Set(PauseState.Waiting);
    }

    // 전송한 판정과 후속 연출이 입력을 돌려준 뒤에만 일시정지 잠금을 잡는다.
    public void Refresh()
    {
        // 이미 일시정지한 뒤 요청이 시작되면 복귀 시 다시 결과 대기로 돌아간다.
        if (State == PauseState.Paused && Requesting)
        {
            _input?.Dispose();
            _input = null;
            Set(PauseState.Waiting);
        }
        if (State != PauseState.Waiting || _requests.IsInputLocked)
        {
            return;
        }
        _input = _requests.LockInput();
        Set(PauseState.Paused);
    }

    public void Continue()
    {
        if (Available && !Requesting && State == PauseState.Paused)
        {
            Reset();
        }
    }

    public async UniTask SaveAndLeaveAsync()
    {
        bool canSave = State == PauseState.Paused || State == PauseState.Failed;
        if (!Available || Requesting || !canSave)
        {
            return;
        }
        int generation = _generation;
        Set(PauseState.Saving);
        // Leave에서 회차 ID를 비우기 전에 읽음과 책갈피까지 확정한다.
        bool saved = await _run.SaveCodexAsync();
        if (_generation != generation || !_run.IsPlaying)
        {
            return;
        }
        if (saved)
        {
            saved = await _time.SaveAsync(suspend: true);
        }
        if (_generation != generation || !_run.IsPlaying)
        {
            return;
        }
        if (saved)
        {
            _run.Leave();
            return;
        }
        Set(PauseState.Failed);
    }

    public void WarnLoss()
    {
        if (Available && State == PauseState.Failed)
        {
            Set(PauseState.ConfirmLoss);
        }
    }

    public void CancelLoss()
    {
        if (Available && State == PauseState.ConfirmLoss)
        {
            Set(PauseState.Failed);
        }
    }

    public void AcceptLoss()
    {
        if (Available && State == PauseState.ConfirmLoss)
        {
            _run.Leave();
        }
    }

    // 화면을 잠시 숨길 때는 일시정지를 유지하고 씬 종료 때만 소유 잠금을 돌려준다.
    public void EndScene()
    {
        _run.Left -= Reset;
        _run.Entered -= Enter;
        Reset();
    }

    private void Reset()
    {
        _generation++;
        _input?.Dispose();
        _input = null;
        _clock?.Dispose();
        _clock = null;
        _buff?.Dispose();
        _buff = null;
        Set(PauseState.Playing);
    }

    private void Set(PauseState state)
    {
        State = state;
        Changed?.Invoke();
    }
}
