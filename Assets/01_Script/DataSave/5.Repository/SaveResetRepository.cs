using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;

public class SaveResetRepository
{
    private readonly Func<string, string, long?, object, UniTask<RpcResponseDto<SaveResetDto>>> _send;

    public SaveResetRepository(Func<string, string, long?, object, UniTask<RpcResponseDto<SaveResetDto>>> send)
    {
        _send = send;
    }

    public UniTask<RpcResponseDto<SaveResetDto>> ResetAsync(string runId, long? version)
    {
        var payload = new Dictionary<string, bool> { { "confirm", true } };
        return _send("reset_game_data", runId, version, payload);
    }
}
