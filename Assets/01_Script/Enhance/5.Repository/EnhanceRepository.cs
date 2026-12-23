using System;
using System.Collections.Generic;
using System.Text.Json;
using Cysharp.Threading.Tasks;

public class EnhanceRepository
{
    private readonly GameRequestManager _gameRequestManager;

    public EnhanceRepository(GameRequestManager gameRequestManager)
    {
        _gameRequestManager = gameRequestManager;
    }

    // buffTimer는 입력을 접수한 순간의 B02 경과 시간이고 B02가 없으면 null이다.
    // playTime은 이 강화로 게임 오버가 됐을 때 회차 시간으로 확정한다.
    public virtual UniTask<RpcResponseDto<EnhanceResultDto>> EnhanceAsync(
        Guid equipmentId, BuffTimerSampleDto buffTimer, PlayTimeDto playTime)
    {
        return _gameRequestManager.SendAsync<EnhanceResultDto>("enhance_equipment", new Dictionary<string, object>
        {
            { "equipment_id", equipmentId }, { "buff_timer", buffTimer }, { "play_time", playTime }
        });
    }

    // playTime은 홀드를 끝낸 순간의 누계다. 성공하면 서버가 엔딩 시간으로 확정한다.
    public virtual UniTask<RpcResponseDto<EnhanceResultDto>> EnhanceFinalAsync(
        Guid equipmentId, Guid attemptId, BuffTimerSampleDto buffTimer, PlayTimeDto playTime)
    {
        return _gameRequestManager.SendAsync<EnhanceResultDto>("enhance_final", new Dictionary<string, object>
        {
            { "equipment_id", equipmentId }, { "attempt_id", attemptId }, { "buff_timer", buffTimer },
            { "play_time", playTime }
        });
    }

    // 결과 값은 없고 state_changes.enhance만 온다.
    public virtual UniTask<RpcResponseDto<JsonElement>> UpdateTargetAsync(int? targetLevel, bool isEnabled)
    {
        return _gameRequestManager.SendAsync<JsonElement>("update_target_level", new Dictionary<string, object>
        {
            { "target_level", targetLevel }, { "is_enabled", isEnabled }
        });
    }
}
