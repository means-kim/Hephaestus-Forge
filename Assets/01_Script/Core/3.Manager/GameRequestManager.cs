using System;
using System.Text.Json;
using Cysharp.Threading.Tasks;

// 게임 상태를 바꾸는 요청을 보내고 세션과 저장 버전을 관리한다.
public class GameRequestManager
{
    private const string LoadGameRpc = "load_game";

    private readonly GameRpcRepository _gameRpcRepository;
    private readonly AuthManager _authManager;
    private readonly RequestManager _requestManager;
    private readonly RunVersion _runVersion;

    public GameRequestManager(
        GameRpcRepository gameRpcRepository, AuthManager authManager, RequestManager requestManager, RunVersion runVersion)
    {
        _gameRpcRepository = gameRpcRepository;
        _authManager = authManager;
        _requestManager = requestManager;
        _runVersion = runVersion;
    }

    // 성공한 응답의 state_changes. 여러 기능의 응답에 실려 오는 상태(강화 미리보기)를 받을 때 쓴다.
    public event Action<JsonElement> StateChangesReceived;

    // 화면이 서버 상태와 어긋났을 때 load_game으로 다시 맞춘다. load_game을 만드는 CORE-09에서 연결한다.
    public Func<UniTask> ReloadState { get; set; }

    // 거절도 응답으로 돌려준다. 이미 지난 응답이면 화면에 적용하지 않도록 null을 돌려준다.
    public async UniTask<RpcResponseDto<TResult>> SendAsync<TResult>(string rpcName, object payload)
    {
        // 재시도할 때도 같은 ID와 내용을 보내도록 요청을 한 번만 만든다.
        RpcRequestDto request = CreateRequest(payload);
        RpcResponseDto<TResult> response = await ExecuteAsync<TResult>(rpcName, request);
        await _authManager.ThrowIfSessionEndedAsync(response.ErrorCode);
        if (response.Success)
        {
            if (!_runVersion.TryAdvance(request.RunId, response.SaveVersion))
            {
                return null;
            }

            StateChangesReceived?.Invoke(response.StateChanges);
            return response;
        }

        await ReloadIfNeededAsync(rpcName, response.ErrorCode);
        return response;
    }

    private RpcRequestDto CreateRequest(object payload)
    {
        if (_authManager.Player == null)
        {
            throw new AuthFailureException(AuthFailure.SessionExpired);
        }

        return new RpcRequestDto(
            Guid.NewGuid().ToString(),
            _runVersion.RunId,
            _authManager.Player.SessionId,
            _runVersion.SaveVersion,
            payload);
    }

    private async UniTask<RpcResponseDto<TResult>> ExecuteAsync<TResult>(string rpcName, RpcRequestDto request)
    {
        try
        {
            return await _requestManager.ExecuteAsync(rpcName, () => _authManager.CallWithSessionAsync(
                () => _gameRpcRepository.CallAsync<TResult>(rpcName, request)));
        }
        catch (RequestAbandonedException)
        {
            // 서버에서 처리됐는지 알 수 없으므로 회차에 다시 들어갈 때 새로 불러온다.
            _runVersion.Clear();
            throw;
        }
    }

    private async UniTask ReloadIfNeededAsync(string rpcName, string errorCode)
    {
        // 불러오기 자체가 거절되면 다시 불러오지 않는다.
        bool canReload = ReloadState != null && rpcName != LoadGameRpc;
        if (canReload && RpcErrorCode.NeedsReload(errorCode))
        {
            await ReloadState();
        }
    }
}
