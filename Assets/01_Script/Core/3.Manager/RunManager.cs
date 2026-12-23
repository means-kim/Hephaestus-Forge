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

    // 이 실행을 구분한다. 완전 재실행이나 새로고침으로만 바뀐다.
    private readonly string _executionId = Guid.NewGuid().ToString();
    private IDisposable _inputLock;
    private IDisposable _timerPause;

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

    // 마지막으로 불러온 회차의 요약
    public RunSummaryDto Run { get; private set; }

    // 타이틀 메뉴에 필요한 정보만 받는다. 저장 상태는 바뀌지 않는다.
    public async UniTask<RunEntryDto> CheckAsync()
    {
        RpcResponseDto<RunEntryDto> response = await _runRepository.LoadAsync("check", _executionId);
        ThrowIfRejected(response);
        if (response.Result.RunResult != null)
        {
            // 결과 화면이 유물과 시너지의 이름을 읽으므로 끝난 회차의 규칙을 먼저 받는다.
            await _masterDataManager.LoadAsync(response.Result.Run.BalanceVersionId);
        }

        SetVersion(response);
        return response.Result;
    }

    // 진행 중인 회차가 있으면 마지막으로 확인한 그 회차를 마감하고 시작한다.
    public async UniTask StartAsync()
    {
        await EnterAsync(await _runRepository.StartAsync(_executionId, _runVersion.RunId == null ? null : _runVersion));
    }

    public async UniTask ResumeAsync()
    {
        await EnterAsync(await _runRepository.LoadAsync("resume", _executionId));
    }

    public void Leave()
    {
        _runVersion.Clear();
        if (!IsPlaying)
        {
            return;
        }

        Pause();
        Left?.Invoke();
    }

    // 화면이 서버 상태와 어긋났을 때 부른다. 회차가 이미 끝났으면 나간다.
    private async UniTask ReloadAsync()
    {
        RpcResponseDto<RunEntryDto> response = await _runRepository.LoadAsync("sync", _executionId);
        if (response.Success)
        {
            await ApplyAsync(response);
            return;
        }

        Leave();
    }

    private async UniTask EnterAsync(RpcResponseDto<RunEntryDto> response)
    {
        ThrowIfRejected(response);
        await ApplyAsync(response);
        _inputLock?.Dispose();
        _inputLock = null;
        _timerPause?.Dispose();
        _timerPause = null;
        Entered?.Invoke();
    }

    private async UniTask ApplyAsync(RpcResponseDto<RunEntryDto> response)
    {
        // 상태를 해석하려면 그 회차의 규칙이 먼저 있어야 한다.
        await _masterDataManager.LoadAsync(response.Result.Run.BalanceVersionId);
        SetVersion(response);
        Run = response.Result.Run;
        _enhanceManager.ApplyStateChanges(response.StateChanges);
        _runStateManager.Restore(response.StateChanges);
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
