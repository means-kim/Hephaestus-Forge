using System;
using System.Text.Json;
using Cysharp.Threading.Tasks;

// 서버의 회생 판정을 보관하고, 강화할 방법이 모두 사라지면 회차에서 나온다.
public class GameFlowManager
{
    private const string StateKey = "flow";

    // 골드가 비용의 이 배수 이상이면 유물을 바꿔 비용이 늘어도 강화할 수 있으므로 서버에 묻지 않는다.
    private const int SafeCostMultiple = 10;

    private readonly GameFlowRepository _repository;
    private readonly RunManager _runManager;
    private readonly RequestStatusManager _requestStatusManager;
    private readonly PlayTimeManager _playTime;
    private IDisposable _recoveryPause;

    // 마지막으로 받은 판정의 번호. 회차에서 나오면 기다리던 판정을 버린다.
    private int _receivedId;

    // 새 판정이 화면에 반영될 때까지 이전 금액과 회생 안내로 행동하지 않는다.
    private bool InputBlocked => IsRecoveryPending || _requestStatusManager.IsInputLocked;

    public GameFlowManager(
        GameFlowRepository repository, GameRequestManager gameRequestManager, RunManager runManager,
        RunStateManager runStateManager, RequestStatusManager requestStatusManager,
        PlayTimeManager playTimeManager = null)
    {
        _repository = repository;
        _runManager = runManager;
        _requestStatusManager = requestStatusManager;
        _playTime = playTimeManager;
        gameRequestManager.StateChangesReceived += Receive;
        runStateManager.Restored += Receive;
        runManager.Left += Clear;
    }

    // 판정이 바뀌면 알린다. 결과 연출이 끝난 뒤에 온다.
    public event Action Changed;

    // 게임 오버 연출. 끝나면 회차에서 나온다. 정하지 않으면 바로 나온다.
    public Func<UniTask> PlayGameOver { get; set; }

    // 회차 밖이거나 아직 받지 못했으면 null이다.
    public RecoveryDto Recovery { get; private set; }
    public bool IsRecoveryPending { get; private set; }

    // 유물 구매나 상점 갱신으로 강화할 방법이 모두 사라질 수 있는지 확인한다. 확인하지 못하면 null이다.
    public async UniTask<bool?> IsLastChanceAsync(RecoveryActionDto action)
    {
        if (InputBlocked)
        {
            return null;
        }

        if (IsSafe(action))
        {
            return false;
        }

        var run = _runManager.Run;
        RpcResponseDto<RecoveryCheckDto> response = await _repository.CheckRecoveryAsync(action);
        // 검사 응답 자체에도 새 판정이 오므로 판정 번호가 아닌 회차를 비교한다.
        if (!IsCurrent(run))
        {
            return null;
        }
        return response?.Success == true ? response.Result?.IsLastChance : null;
    }

    public event Action<string, RunEntryDto> Abandoned;

    // 포기 응답은 요청한 회차의 결과로만 다룬다.
    public async UniTask<bool> AbandonAsync(PlayTimeDto playTime)
    {
        if (InputBlocked || Recovery?.IsRecoverable != true)
        {
            return false;
        }

        var run = _runManager.Run;
        RpcResponseDto<RunEntryDto> response = await _repository.AbandonAsync(playTime);
        if (response?.Success != true || !IsCurrent(run))
        {
            return false;
        }

        _runManager.Leave();
        Abandoned?.Invoke(run.RunId, response.Result);
        return true;
    }

    // 이어하기로 같은 ID를 다시 불러온 경우에도 새 화면을 닫지 않는다.
    private bool IsCurrent(RunSummaryDto run) => _runManager.IsPlaying && ReferenceEquals(run, _runManager.Run);

    private bool IsSafe(RecoveryActionDto action)
    {
        if (Recovery?.IsReady != true)
        {
            return false;
        }

        // 갱신은 골드와 비용을 바꾸지 않는다.
        return action.Type == RecoveryActionDto.RefreshShop || Recovery.Gold >= Recovery.Cost * SafeCostMultiple;
    }

    private void Receive(JsonElement stateChanges)
    {
        bool hasState = stateChanges.ValueKind == JsonValueKind.Object;
        if (hasState && stateChanges.TryGetProperty(StateKey, out JsonElement flow))
        {
            ApplyAsync(flow.Deserialize<RecoveryDto>()).Forget();
        }
    }

    private async UniTaskVoid ApplyAsync(RecoveryDto recovery)
    {
        int id = ++_receivedId;
        IsRecoveryPending = true;
        // 응답을 받은 쪽이 연출을 시작하며 입력을 잠글 틈을 준다.
        await UniTask.Yield();
        await UniTask.WaitWhile(() => id == _receivedId && _requestStatusManager.IsInputLocked);
        if (id != _receivedId)
        {
            return;
        }

        IsRecoveryPending = false;
        SetRecovery(recovery);
        if (id == _receivedId && recovery.IsExhausted)
        {
            await EndAsync(id);
        }
    }

    // 결과 화면이 생기기 전까지는 연출 뒤에 타이틀로 나간다.
    private async UniTask EndAsync(int id)
    {
        if (PlayGameOver != null)
        {
            await PlayGameOver();
        }

        // 연출 중에 통신이 끊겨 이미 나왔으면 다시 나가지 않는다.
        if (id == _receivedId)
        {
            _runManager.Leave();
        }
    }

    private void SetRecovery(RecoveryDto recovery)
    {
        // 포기 확인도 회생 안내에 포함한다. 전체 시간은 계속 재고 실제 시간과 B02만 멈춘다.
        if (recovery?.IsRecoverable == true)
        {
            _recoveryPause ??= _playTime?.PauseBuffs();
        }
        else
        {
            _recoveryPause?.Dispose();
            _recoveryPause = null;
        }
        Recovery = recovery;
        Changed?.Invoke();
    }

    private void Clear()
    {
        _receivedId++;
        IsRecoveryPending = false;
        SetRecovery(null);
    }
}
