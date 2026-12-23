using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;

public class SellRepository
{
    private readonly GameRequestManager _gameRequestManager;

    public SellRepository(GameRequestManager gameRequestManager)
    {
        _gameRequestManager = gameRequestManager;
    }

    public virtual UniTask<RpcResponseDto<SellResponseDto>> SellAsync(Guid equipmentId)
    {
        return _gameRequestManager.SendAsync<SellResponseDto>(
            "sell_equipment", new Dictionary<string, Guid> { { "equipment_id", equipmentId } });
    }

    public virtual UniTask<RpcResponseDto<SellResponseDto>> SellBatchAsync(IReadOnlyList<Guid> equipmentIds)
    {
        return _gameRequestManager.SendAsync<SellResponseDto>(
            "sell_equipment_batch", new Dictionary<string, IReadOnlyList<Guid>> { { "equipment_ids", equipmentIds } });
    }
}
