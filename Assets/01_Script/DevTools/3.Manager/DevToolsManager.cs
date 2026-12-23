#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Text.Json;
using Cysharp.Threading.Tasks;

public sealed class DevToolsManager
{
    private readonly DevToolsRepository _repository;
    private readonly AuthManager _auth;
    private readonly RunManager _run;
    private readonly RunStateManager _state;
    private readonly RequestStatusManager _status;
    private readonly BuffManager _buffs;
    private IDisposable _input;
    private IDisposable _pause;
    private string _session;
    private string _runId;

    public DevToolsManager(DevToolsRepository repository, AuthManager auth, RunManager run,
        RunStateManager state, RequestStatusManager status, BuffManager buffs)
    {
        _repository = repository;
        _auth = auth;
        _run = run;
        _state = state;
        _status = status;
        _buffs = buffs;
        _run.Left += Close;
    }

    public bool IsDeveloper => _auth.Player?.Profile?.IsDeveloper == true;
    public bool Available => IsDeveloper && _run.IsPlaying;
    public bool Busy { get; private set; }
    public string Output { get; private set; } = "";
    public bool Opened => _input != null;
    public event Action ResetWarningRequested;

    public bool IsCurrent()
    {
        if (!Available || _session != _auth.Player.SessionId)
        {
            return false;
        }
        return _runId != null && _run.Run?.RunId == _runId;
    }

    public void Open()
    {
        if (!Available || _status.IsInputLocked)
        {
            return;
        }
        if (Busy || _run.Run == null)
        {
            return;
        }
        _session = _auth.Player.SessionId;
        _runId = _run.Run.RunId;
        _input = _status.LockInput();
        _pause = _buffs.PauseTimer();
    }

    public void Close()
    {
        _session = null;
        _runId = null;
        Output = "";
        _input?.Dispose();
        _input = null;
        _pause?.Dispose();
        _pause = null;
    }

    public async UniTask RequestResetAsync()
    {
        if (!IsDeveloper || _run.IsPlaying)
        {
            return;
        }
        if (Busy || _status.Status != RequestStatus.Idle)
        {
            return;
        }
        Busy = true;
        string session = _auth.Player.SessionId;
        try
        {
            var response = await _repository.ExecuteAsync(DevCommand.Reset, "");
            if (response?.Success != true || _auth.Player?.SessionId != session)
            {
                return;
            }
            if (!IsDeveloper || _run.IsPlaying)
            {
                return;
            }
            if (response.Result.GetProperty("data").GetProperty("open_reset_confirmation").GetBoolean())
            {
                ResetWarningRequested?.Invoke();
            }
        }
        finally
        {
            Busy = false;
        }
    }

    public async UniTask ExecuteAsync(DevCommand command, string value)
    {
        if (!IsCurrent() || Busy)
        {
            return;
        }
        if (_status.Status != RequestStatus.Idle || !Opened)
        {
            return;
        }
        Busy = true;
        Output = "";
        string session = _session;
        string runId = _runId;
        try
        {
            var response = await _repository.ExecuteAsync(command, value);
            // 창을 닫아도 이미 확정한 조작은 같은 회차에 반영한다.
            if (_auth.Player?.SessionId != session || _run.Run?.RunId != runId)
            {
                return;
            }
            if (response?.Success == true && !command.IsQuery)
            {
                if (_run.IsPlaying)
                {
                    _state.Apply(response.StateChanges);
                }
                if (response.RunResult != null)
                {
                    Close();
                    return;
                }
            }
            if (!IsCurrent())
            {
                return;
            }
            if (response?.Success != true)
            {
                Output = response?.Message ?? "최신 회차 상태를 확인하세요.";
                return;
            }
            Output = JsonSerializer.Serialize(response.Result, new JsonSerializerOptions { WriteIndented = true });
        }
        finally
        {
            Busy = false;
        }
    }
}
#endif
