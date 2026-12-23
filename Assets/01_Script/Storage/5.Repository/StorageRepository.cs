using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;

public class StorageRepository
{
    private readonly GameRequestManager _requests;

    public StorageRepository(GameRequestManager requests)
    {
        _requests = requests;
    }

    public virtual UniTask<RpcResponseDto<StorageResponseDto>> StoreAsync(Guid active, int slot, Guid? sell)
    {
        var payload = Payload(active, slot);
        if (sell.HasValue)
        {
            payload.Add("sell_equipment_id", sell.Value);
        }

        return _requests.SendAsync<StorageResponseDto>("store_equipment", payload);
    }

    public virtual UniTask<RpcResponseDto<StorageResponseDto>> SwapAsync(Guid target, int slot)
    {
        return _requests.SendAsync<StorageResponseDto>("swap_equipment", Payload(target, slot));
    }

    public UniTask<RpcResponseDto<StorageResponseDto>> MoveAsync(int from, int to, Guid source, Guid? target)
    {
        return SendMoveAsync("move_storage_slot", new Dictionary<string, object>
        {
            { "from_slot", from },
            { "to_slot", to },
            { "source_equipment_id", source },
            { "target_equipment_id", target }
        });
    }

    protected virtual UniTask<RpcResponseDto<StorageResponseDto>> SendMoveAsync(string rpc, object payload)
    {
        return _requests.SendAsync<StorageResponseDto>(rpc, payload);
    }

    private static Dictionary<string, object> Payload(Guid id, int slot)
    {
        return new Dictionary<string, object> { { "equipment_id", id }, { "slot_index", slot } };
    }
}
