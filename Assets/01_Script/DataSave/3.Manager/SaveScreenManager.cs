using System;
using System.Collections.Generic;
using System.Text.Json;
using Cysharp.Threading.Tasks;

public class SaveScreenManager
{
    private const double HoldSeconds = 3;
    private const int RelicSlotCount = 5;
    private readonly SaveResetRepository _repository;
    private readonly RequestStatusManager _requests;
    private readonly Func<string> _session;
    private readonly Func<double> _clock;
    private readonly Func<bool> _atTitle;
    private readonly RunVersion _version;
    private readonly HashSet<string> _handled = new();
    private string _run;
    private long? _expected;
    private UniTaskCompletionSource<bool> _notice;
    private string _owner;
    private double _start;
    private int _generation;
    private bool _loginRequired;

    public SaveScreenManager(SaveResetRepository repository, RequestStatusManager requests, RunVersion version,
        Func<string> session, Func<bool> atTitle, Func<double> clock)
    {
        _repository = repository;
        _requests = requests;
        _version = version;
        _session = session;
        _atTitle = atTitle;
        _clock = clock;
    }

    public event Action Changed;
    public event Action RequireLogin;
    public string Message { get; private set; }
    public SaveScreenState State { get; private set; }
    public float Progress => State == SaveScreenState.Holding
        ? (float)Math.Clamp((_clock() - _start) / HoldSeconds, 0, 1) : 0;

    private bool IsConsistent(RunEntryDto entry, long? version)
    {
        var run = entry.Run;
        var report = entry.RunResult;
        if (run == null)
        {
            return report == null;
        }
        if (version is not > 0 || string.IsNullOrWhiteSpace(run.RunId))
        {
            return false;
        }
        // 타이틀 조회는 Saved를 비운다. 이어하기와 동기화에서는 회차 교체 시에도 저장 버전이 증가한다.
        if (_version.SaveVersion is long known
            && (version < known || (version == known && run.RunId != _version.RunId)))
        {
            return false;
        }
        if (string.IsNullOrWhiteSpace(run.BalanceVersionId))
        {
            return false;
        }
        if (run.IsInProgress)
        {
            return report == null;
        }
        if (run.Status is not ("cleared" or "game_over" or "abandoned"))
        {
            return false;
        }
        // 본편 시작 전과 결과 확인 후에는 끝난 회차에도 결과가 없다.
        if (report == null)
        {
            return true;
        }
        if (report.RunId != run.RunId || report.Status != run.Status)
        {
            return false;
        }
        // 저장 조회에서는 탄생 연출을 다시 시작하지 않는다. 게임 오버와 포기는 결과만 복원한다.
        return report.EndingPhase == "result"
            || (run.Status == "cleared" && report.EndingPhase is "ending" or "credits");
    }

    // 단순 조회에는 유물 목록이 없다. 목록이 오면 복구 안내와 상태 반영 전에 배치를 확인한다.
    private static bool HasValidRelics(JsonElement changes)
    {
        if (changes.ValueKind != JsonValueKind.Object || !changes.TryGetProperty("relics", out var relics))
        {
            return true;
        }
        if (relics.ValueKind != JsonValueKind.Array || relics.GetArrayLength() > RelicSlotCount)
        {
            return false;
        }

        var slots = new HashSet<int>();
        var ids = new HashSet<string>();
        var instances = new HashSet<Guid>();
        foreach (var item in relics.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object
                || !item.TryGetProperty("slot_index", out var slot) || slot.ValueKind != JsonValueKind.Number
                || !slot.TryGetInt32(out int index) || index is < 0 or >= RelicSlotCount || !slots.Add(index))
            {
                return false;
            }
            if (!item.TryGetProperty("relic_id", out var id) || id.ValueKind != JsonValueKind.String
                || string.IsNullOrWhiteSpace(id.GetString()) || !ids.Add(id.GetString()))
            {
                return false;
            }
            if (!item.TryGetProperty("instance_id", out var instance) || instance.ValueKind != JsonValueKind.String
                || !instance.TryGetGuid(out var key) || !instances.Add(key))
            {
                return false;
            }
        }
        return true;
    }

    // Normal일 때만 원래 응답 처리를 계속한다. 일반 거절은 기존 오류 처리에 맡긴다.
    public async UniTask<SaveRecoveryDecision> HandleAsync<T>(RpcResponseDto<T> response, bool saveRecovered)
    {
        if (response == null)
        {
            return SaveRecoveryDecision.Stop;
        }
        if (response.Success)
        {
            if (response.Result is RunEntryDto entry
                && (!IsConsistent(entry, response.SaveVersion) || !HasValidRelics(response.StateChanges)))
            {
                return SaveRecoveryDecision.Stop;
            }
            if (!saveRecovered)
            {
                return SaveRecoveryDecision.Normal;
            }
        }
        else
        {
            if (response.ErrorCode != "SAVE_FAILED" || response.StateChanges.ValueKind != JsonValueKind.Object)
            {
                return SaveRecoveryDecision.Normal;
            }
            if (!response.StateChanges.TryGetProperty("save_recovery", out var recovery))
            {
                return SaveRecoveryDecision.Normal;
            }
            if (recovery.ValueKind != JsonValueKind.String)
            {
                return SaveRecoveryDecision.Normal;
            }
            if (recovery.ValueEquals("reload_required"))
            {
                return Remember(response.RequestId) ? SaveRecoveryDecision.Reload : SaveRecoveryDecision.Stop;
            }
            if (!recovery.ValueEquals("unavailable"))
            {
                return SaveRecoveryDecision.Normal;
            }
        }
        if (State != SaveScreenState.Closed || string.IsNullOrEmpty(_session()))
        {
            return SaveRecoveryDecision.Stop;
        }
        if (!Remember(response.RequestId))
        {
            return SaveRecoveryDecision.Stop;
        }
        _owner = _session();
        Message = string.IsNullOrWhiteSpace(response.Message) ? null : response.Message;
        // 안내를 보는 동안 타이틀에서 다른 저장을 확인했다면 이전 응답을 적용하지 않는다.
        string run = _version.RunId;
        long? version = _version.SaveVersion;
        var notice = new UniTaskCompletionSource<bool>();
        _notice = notice;
        Set(response.Success ? SaveScreenState.Recovered : SaveScreenState.NoBackup);
        if (!await notice.Task)
        {
            return SaveRecoveryDecision.Stop;
        }
        return run == _version.RunId && version == _version.SaveVersion
            ? SaveRecoveryDecision.Normal : SaveRecoveryDecision.Stop;
    }

    private bool Remember(string id) => string.IsNullOrEmpty(id) || _handled.Add(id);

    public void Warn()
    {
        if (State != SaveScreenState.Closed || !CanReset())
        {
            return;
        }
        _owner = _session();
        _run = _version.RunId;
        _expected = _version.SaveVersion;
        _requests.Changed += RequestChanged;
        Set(SaveScreenState.Warning);
    }

    private void RequestChanged(RequestStatus status)
    {
        if (status != RequestStatus.Idle)
        {
            Cancel();
        }
    }

    public void BeginHold()
    {
        if (State != SaveScreenState.Warning || !CanReset())
        {
            return;
        }
        _start = _clock();
        Set(SaveScreenState.Holding);
    }

    public void Release()
    {
        if (State == SaveScreenState.Holding)
        {
            Set(SaveScreenState.Warning);
        }
    }

    public void Cancel()
    {
        if (State is SaveScreenState.Warning or SaveScreenState.Holding)
        {
            Clear();
        }
    }

    public async UniTask TickAsync()
    {
        if (State != SaveScreenState.Holding)
        {
            return;
        }
        if (!CanReset())
        {
            Cancel();
            return;
        }
        double elapsed = _clock() - _start;
        if (double.IsNaN(elapsed) || elapsed < HoldSeconds)
        {
            return;
        }

        int generation = _generation;
        _requests.Changed -= RequestChanged;
        Set(SaveScreenState.Sending);
        if (generation != _generation)
        {
            return;
        }
        SaveScreenState result;
        try
        {
            var response = await _repository.ResetAsync(_run, _expected);
            result = response switch
            {
                { Success: true, Result: { Reset: true } } => SaveScreenState.Completed,
                { Success: false, ErrorCode: RpcErrorCode.VersionConflict or RpcErrorCode.RequestConflict }
                    => SaveScreenState.Conflict,
                { Success: false } => SaveScreenState.Rejected,
                _ => SaveScreenState.Unknown
            };
        }
        catch (AuthFailureException)
        {
            // 초기화가 확정된 뒤 응답을 잃으면 재시도에서 인증이 먼저 풀릴 수 있다.
            // 이 안내를 확인할 때도 로그아웃 상태일 때만 로그인 화면으로 보낸다.
            if (generation == _generation && _session() == null)
            {
                _owner = null;
            }
            result = SaveScreenState.Unknown;
        }
        catch (Exception exception) when (exception is RequestAbandonedException or OperationCanceledException)
        {
            // 응답 유실 시 새 요청으로 초기화를 반복하지 않는다.
            result = SaveScreenState.Unknown;
        }
        catch
        {
            if (generation == _generation)
            {
                Set(SaveScreenState.Unknown);
            }
            throw;
        }
        if (generation != _generation)
        {
            return;
        }
        if (_owner != _session())
        {
            Clear();
            return;
        }
        Set(result);
    }

    public void Confirm()
    {
        if (State is SaveScreenState.Closed or SaveScreenState.Sending or SaveScreenState.SigningOut)
        {
            return;
        }
        if (State is SaveScreenState.Warning or SaveScreenState.Holding)
        {
            return;
        }
        bool current = _owner == _session();
        var state = State;
        // 충돌 응답의 버전만으로 초기화 대상을 바꾸지 않는다. 로그인 후 회차와 버전을 함께 다시 조회한다.
        _loginRequired = current && state is SaveScreenState.Completed or SaveScreenState.Unknown or SaveScreenState.Conflict;
        if (_loginRequired)
        {
            // 인증 정보는 즉시 지워지지만 로그아웃 통신이 끝나야 SignedOut에서 Disconnect를 호출한다.
            Set(SaveScreenState.SigningOut);
            RequireLogin?.Invoke();
            // 이미 인증이 끝난 뒤 결과를 확인했다면 대기할 기존 세션이 없다.
            if (!_loginRequired || (_owner != null && _session() == null))
            {
                return;
            }
        }
        var notice = _notice;
        _notice = null;
        Clear();
        notice?.TrySetResult(current && state == SaveScreenState.Recovered);
    }

    public void Disconnect()
    {
        _handled.Clear();
        _loginRequired = false;
        Clear();
    }

    private void Clear()
    {
        _requests.Changed -= RequestChanged;
        _generation++;
        _owner = null;
        Message = null;
        _run = null;
        _expected = null;
        var notice = _notice;
        _notice = null;
        Set(SaveScreenState.Closed);
        notice?.TrySetResult(false);
    }

    private bool CanReset()
    {
        if (_loginRequired)
        {
            return false;
        }
        // 회차 밖에서는 RunManager가 게임 입력을 잠근다. 타이틀 동작은 통신 상태로 구분한다.
        if (!_atTitle() || _requests.Status != RequestStatus.Idle)
        {
            return false;
        }
        string session = _session();
        if (string.IsNullOrEmpty(session))
        {
            return false;
        }
        if (_owner == null)
        {
            return true;
        }
        if (_owner != session || _run != _version.RunId)
        {
            return false;
        }
        return _expected == _version.SaveVersion;
    }

    private void Set(SaveScreenState state)
    {
        State = state;
        Changed?.Invoke();
    }
}
