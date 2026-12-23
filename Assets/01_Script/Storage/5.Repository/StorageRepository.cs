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

    private static Dictionary<string, object> Payload(Guid id, int slot)
    {
        return new Dictionary<string, object> { { "equipment_id", id }, { "slot_index", slot } };
    }
}
