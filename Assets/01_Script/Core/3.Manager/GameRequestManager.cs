using System;
using Cysharp.Threading.Tasks;

// 게임 상태를 바꾸는 요청을 보내고 세션과 저장 버전을 관리한다.
public class GameRequestManager
{
    private readonly GameRpcRepository _gameRpcRepository;
    private readonly AuthManager _authManager;
    private readonly RunVersion _runVersion;

    public GameRequestManager(GameRpcRepository gameRpcRepository, AuthManager authManager, RunVersion runVersion)
    {
        _gameRpcRepository = gameRpcRepository;
        _authManager = authManager;
        _runVersion = runVersion;
    }

    // 재시도할 때 같은 ID와 내용을 보내도록 요청을 먼저 만들어 둔다.
    public RpcRequestDto CreateRequest(object payload)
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

    // 거절도 응답으로 돌려준다. 이미 지난 응답이면 화면에 적용하지 않도록 null을 돌려준다.
    public async UniTask<RpcResponseDto<TResult>> SendAsync<TResult>(string rpcName, RpcRequestDto request)
    {
        await _authManager.RefreshSessionIfNeededAsync();
        RpcResponseDto<TResult> response = await _gameRpcRepository.CallAsync<TResult>(rpcName, request);
        await _authManager.ThrowIfSessionEndedAsync(response.ErrorCode);
        if (!response.Success)
        {
            return response;
        }

        return _runVersion.TryAdvance(request.RunId, response.SaveVersion) ? response : null;
    }
}
