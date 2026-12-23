using System;
using Cysharp.Threading.Tasks;

// 회차에 들어가고 나온다. 회차 밖에서는 게임 입력과 B02의 시간을 멈춘다.
public class RunManager
{
    private readonly RunRepository _runRepository;
    private readonly RunVersion _runVersion;
    private readonly MasterDataManager _masterDataManager;
    private readonly RequestStatusManager _requestStatusManager;
    private readonly BuffManager _buffManager;
    private readonly EnhanceManager _enhanceManager;
    private readonly RunStateManager _runStateManager;

    // 같은 실행에서 씬을 다시 만들더라도 서버가 재실행으로 판단해 일반 버프를 지우지 않게 한다.
    private static string _currentExecutionId;
    private readonly string _executionId = _currentExecutionId ??= Guid.NewGuid().ToString();
    private IDisposable _inputLock;
    private IDisposable _syncLock;
    private IDisposable _timerPause;
    private int _entryGeneration;

#if UNITY_EDITOR
    // 도메인 재로드를 끈 에디터에서도 새 Play는 별도 실행이다.
    [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetExecutionId() => _currentExecutionId = null;
#endif

    public RunManager(
        RunRepository runRepository, RunVersion runVersion, MasterDataManager masterDataManager,
        GameRequestManager gameRequestManager, RequestStatusManager requestStatusManager, BuffManager buffManager,
        EnhanceManager enhanceManager, RunStateManager runStateManager)
    {
        _runRepository = runRepository;
        _runVersion = runVersion;
        _masterDataManager = masterDataManager;
        _requestStatusManager = requestStatusManager;
        _buffManager = buffManager;
        _enhanceManager = enhanceManager;
        _runStateManager = runStateManager;
        gameRequestManager.ReloadState = ReloadAsync;
        gameRequestManager.Interrupted += Leave;
        Pause();
    }

    // 회차에 들어가 상태를 모두 반영했다.
    public event Action Entered;

    // 회차에서 나왔다. 저장은 서버에 그대로 있다.
    public event Action Left;

    public bool IsPlaying => _inputLock == null;
    public bool IsSynchronizing => _syncLock != null;

    // 저장을 복구했거나 복구할 수 없다는 안내를 보여 준다. 계속 진행해도 되면 true다. 화면이 없으면 비어 있다.
    public Func<RpcResponseDto<RunEntryDto>, UniTask<bool>> ConfirmRecovery { get; set; }

    // 타이틀에서 마지막으로 확인한 저장. 끝난 회차도 남아 있으므로 데이터를 초기화할 때는 이 값을 보낸다.
    public RunVersion Saved { get; } = new();

    // 마지막으로 불러온 회차의 요약
    public RunSummaryDto Run { get; private set; }

    // 타이틀 메뉴에 필요한 정보만 받는다. 저장 상태는 바뀌지 않는다.
    public async UniTask<RunEntryDto> CheckAsync()
    {
        int generation = ++_entryGeneration;
        RpcResponseDto<RunEntryDto> response = await _runRepository.LoadAsync("check", _executionId);
        RequireCurrentEntry(generation);
        Saved.Clear();
        await ConfirmRecoveryAsync(response);
        RequireCurrentEntry(generation);
        ThrowIfRejected(response);

        if (response.Result.RunResult != null)
        {
            // 결과 화면이 유물과 시너지의 이름을 읽으므로 끝난 회차의 규칙을 먼저 받는다.
            await _masterDataManager.LoadAsync(response.Result.Run.BalanceVersionId);
            RequireCurrentEntry(generation);
        }

        if (response.Result.Run != null)
        {
            Saved.Start(response.Result.Run.RunId, response.SaveVersion.Value);
        }
        SetVersion(response);
        return response.Result;
    }

    // 진행 중인 회차가 있으면 마지막으로 확인한 그 회차를 마감하고 시작한다.
    public async UniTask StartAsync()
    {
        int generation = ++_entryGeneration;
        var response = await _runRepository.StartAsync(_executionId, _runVersion.RunId == null ? null : _runVersion);
        await EnterAsync(response, generation);
    }

    public async UniTask ResumeAsync()
    {
        int generation = ++_entryGeneration;
        RpcResponseDto<RunEntryDto> response = await _runRepository.LoadAsync("resume", _executionId);
        RequireCurrentEntry(generation);
        // 거절되면 타이틀이 저장을 다시 확인하면서 안내하므로 여기서는 성공만 안내한다.
        ThrowIfRejected(response);
        await ConfirmRecoveryAsync(response);
        await EnterAsync(response, generation);
    }

    public UniTask<bool> SaveCodexAsync() => _runStateManager.SaveCodexAsync();

    public void Leave()
    {
        // 타이틀에서 복구 확인이나 재도전 응답을 기다리다 로그아웃해도 이전 진입을 취소한다.
        _entryGeneration++;
        _syncLock?.Dispose();
        _syncLock = null;
        _runVersion.Clear();
        if (!IsPlaying)
        {
            return;
        }

        Pause();
        Left?.Invoke();
    }

    // 통신 입력 잠금이 풀린 뒤에도 복구 확인과 상태 반영이 끝나기 전에는 계속할 수 없다.
    private async UniTask ReloadAsync()
    {
        if (!IsPlaying || IsSynchronizing)
        {
            return;
        }

        var sync = _syncLock = _requestStatusManager.LockInput();
        try
        {
            var response = await _runRepository.LoadAsync("sync", _executionId);
            if (_syncLock != sync)
            {
                return;
            }
            // 교체되거나 종료된 회차는 타이틀에서 다시 확인한다.
            if (!response.Success || response.Result?.HasRunInProgress != true
                || response.Result.Run.RunId != _runVersion.RunId)
            {
                Leave();
                return;
            }
            await ConfirmRecoveryAsync(response);
            bool CanApply() => _syncLock == sync && response.SaveVersion >= _runVersion.SaveVersion;
            if (!CanApply())
            {
                return;
            }
            await _masterDataManager.LoadAsync(response.Result.Run.BalanceVersionId);
            if (CanApply())
            {
                Apply(response);
            }
        }
        catch (RunRejectedException)
        {
            if (_syncLock == sync)
            {
                Leave();
            }
        }
        finally
        {
            if (_syncLock == sync)
            {
                _syncLock = null;
                sync.Dispose();
            }
        }
    }

    private void RequireCurrentEntry(int generation)
    {
        if (generation != _entryGeneration)
        {
            throw new RequestAbandonedException(null);
        }
    }

    private async UniTask EnterAsync(RpcResponseDto<RunEntryDto> response, int generation)
    {
        RequireCurrentEntry(generation);
        ThrowIfRejected(response);
        await _masterDataManager.LoadAsync(response.Result.Run.BalanceVersionId);
        RequireCurrentEntry(generation);
        Apply(response);
        _inputLock?.Dispose();
        _inputLock = null;
        _timerPause?.Dispose();
        _timerPause = null;
        Entered?.Invoke();
    }

    private void Apply(RpcResponseDto<RunEntryDto> response)
    {
        SetVersion(response);
        Run = response.Result.Run;
        _enhanceManager.ApplyStateChanges(response.StateChanges);
        _runStateManager.Restore(response.StateChanges);
    }

    // 안내를 확인할 때까지 게임 입력을 막는다.
    private async UniTask ConfirmRecoveryAsync(RpcResponseDto<RunEntryDto> response)
    {
        if (ConfirmRecovery == null)
        {
            return;
        }

        using IDisposable inputLock = _requestStatusManager.LockInput();
        if (!await ConfirmRecovery(response))
        {
            throw new RunRejectedException(response.ErrorCode ?? RpcErrorCode.SaveFailed);
        }
    }

    private void SetVersion(RpcResponseDto<RunEntryDto> response)
    {
        if (response.Result.HasRunInProgress)
        {
            _runVersion.Start(response.Result.Run.RunId, response.SaveVersion.Value);
            return;
        }

        _runVersion.Clear();
    }

    private void Pause()
    {
        _inputLock = _requestStatusManager.LockInput();
        _timerPause = _buffManager.PauseTimer();
    }

    private static void ThrowIfRejected(RpcResponseDto<RunEntryDto> response)
    {
        if (!response.Success)
        {
            throw new RunRejectedException(response.ErrorCode);
        }
    }
}
