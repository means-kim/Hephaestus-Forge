#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Text.Json;
using Cysharp.Threading.Tasks;

public class DevToolsRepository
{
    private const string Rpc = "dev_tools";
    private readonly GameRequestManager _requests;
    private readonly RunVersion _version;

    public DevToolsRepository(GameRequestManager requests, RunVersion version)
    {
        _requests = requests;
        _version = version;
    }

    public virtual UniTask<RpcResponseDto<JsonElement>> ExecuteAsync(DevCommand command, string value)
    {
        var payload = command.Payload(value);
        // 조회는 저장 버전을 올리거나 게임 상태를 다시 반영하지 않는다.
        return command.IsQuery
            ? _requests.EnterAsync<JsonElement>(Rpc, _version.RunId, _version.SaveVersion, payload)
            : _requests.SendAsync<JsonElement>(Rpc, payload);
    }
}
#endif
