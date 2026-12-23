using System.Collections.Generic;
using Cysharp.Threading.Tasks;

// 회생 검사와 포기를 요청한다.
public class GameFlowRepository
{
    private readonly GameRequestManager _gameRequestManager;

    public GameFlowRepository(GameRequestManager gameRequestManager)
    {
        _gameRequestManager = gameRequestManager;
    }

    // action이 null이면 지금 상태만 다시 판정한다.
    public virtual UniTask<RpcResponseDto<RecoveryCheckDto>> CheckRecoveryAsync(RecoveryActionDto action)
    {
        return _gameRequestManager.SendAsync<RecoveryCheckDto>(
            "check_recovery", new Dictionary<string, object> { { "action", action } });
    }

    // 종료한 회차 ID는 요청 봉투 대신 payload에만 넣는다.
    public virtual UniTask<RpcResponseDto<RunEntryDto>> ConfirmResultAsync(string runId)
    {
        return _gameRequestManager.EnterAsync<RunEntryDto>(
            "update_ending_phase", null, null, new EndingPhaseRequestDto(runId, "confirmed"));
    }

    // 회생 안내가 유효할 때만 서버가 포기로 마감한다.
    public virtual UniTask<RpcResponseDto<RunEntryDto>> AbandonAsync(PlayTimeDto playTime)
    {
        return _gameRequestManager.SendAsync<RunEntryDto>(
            "finish_run", new Dictionary<string, object> { { "play_time", playTime } });
    }
}
