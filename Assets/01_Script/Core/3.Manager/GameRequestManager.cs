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

    // 이번 요청으로 회차가 끝났다. 요청한 회차의 ID와 결과를 넘긴다.
    public event Action<string, RunResultDto> RunEnded;

    // 통신에 끝내 실패했거나 세션이 끝나 회차를 이어 갈 수 없다.
    public event Action Interrupted;

    // 화면이 서버 상태와 어긋났을 때 load_game으로 다시 맞춘다. RunManager가 정한다.
    public Func<UniTask> ReloadState { get; set; }

    // 서버로 보낼 때마다 (RPC 이름, 요청, 입력을 막지 않는지)로 부른다. 돌려준 함수는 끝났을 때 (거절 코드, 예외)로 부른다.
    // 분석이 통신 기록을 남길 때 쓰고, 남기지 않으면 null을 돌려준다.
    public Func<string, RpcRequestDto, bool, Action<string, Exception>> AttemptStarted { get; set; }

    // 거절도 응답으로 돌려준다. 이미 지난 응답이면 화면에 적용하지 않도록 null을 돌려준다.
    public async UniTask<RpcResponseDto<TResult>> SendAsync<TResult>(string rpcName, object payload)
    {
        // 재시도할 때도 같은 ID와 내용을 보내도록 요청을 한 번만 만든다.
        long generation = _runVersion.Generation;
        RpcRequestDto request = CreateRequest(_runVersion.RunId, _runVersion.SaveVersion, payload);
        RpcResponseDto<TResult> response = await ExecuteAsync<TResult>(rpcName, request, generation);
        // 이전 회차의 거절로 새 회차를 다시 불러오지 않는다.
        if (response == null || generation != _runVersion.Generation)
        {
            return null;
        }

        if (response.Success)
        {
            if (!_runVersion.TryAdvance(request.RunId, response.SaveVersion))
            {
                return null;
            }

            if (response.RunResult != null)
            {
                RunEnded?.Invoke(request.RunId, response.RunResult);
            }

            StateChangesReceived?.Invoke(response.StateChanges);
            return response;
        }

        await ReloadIfNeededAsync(rpcName, response.ErrorCode);
        return response;
    }

    // 입력을 막지 않고 한 번만 보낸다. 저장 버전을 바꾸지 않고, 못 보내면 다음 저장이 대신하는 요청에만 쓴다.
    public async UniTask<bool> SendBackgroundAsync(string rpcName, object payload)
    {
        string sessionId = _authManager.Player?.SessionId;
        long generation = _runVersion.Generation;
        bool pending = true;
        try
        {
            RpcRequestDto request = CreateRequest(_runVersion.RunId, null, payload);
            bool CanSend() => pending && IsCurrentSession(request) && generation == _runVersion.Generation;

            // 제한 시간이 끝나도 통신이나 인증 갱신은 뒤늦게 끝날 수 있다.
            async UniTask<RpcResponseDto<JsonElement>> SendIfCurrentAsync()
            {
                if (!CanSend())
                {
                    return null;
                }
                try
                {
                    return await AttemptAsync<JsonElement>(rpcName, request, true);
                }
                catch (RequestFailedException exception) when (exception.Failure == RequestFailure.Unauthorized && !CanSend())
                {
                    return null;
                }
            }

            RpcResponseDto<JsonElement> response = await RequestManager.LimitAsync(
                RequestPolicy.GetLimit(rpcName), () => _authManager.CallWithSessionAsync(SendIfCurrentAsync));
            if (response == null || !IsCurrentSession(request))
            {
                return false;
            }

            await _authManager.ThrowIfSessionEndedAsync(response.ErrorCode);
            // 이전 회차의 저장 완료로 새 회차의 변경 표시를 지우지 않는다.
            return response.Success && generation == _runVersion.Generation;
        }
        catch (RequestFailedException)
        {
            return false;
        }
        catch (AuthFailureException)
        {
            // 로그아웃 통신이 끝나기 전에 새로 로그인했을 수 있다.
            if (_authManager.Player == null || _authManager.Player.SessionId == sessionId)
            {
                Interrupt();
            }
            return false;
        }
        finally
        {
            pending = false;
        }
    }

    // 회차를 시작하거나 불러오는 요청. 응답의 회차와 버전은 RunManager가 정한다. 응답 전에 로그아웃했으면 포기한 요청으로 본다.
    public async UniTask<RpcResponseDto<TResult>> EnterAsync<TResult>(
        string rpcName, string runId, long? saveVersion, object payload)
    {
        return await ExecuteAsync<TResult>(rpcName, CreateRequest(runId, saveVersion, payload), generation: null)
            ?? throw new RequestAbandonedException(null);
    }

    private RpcRequestDto CreateRequest(string runId, long? saveVersion, object payload)
    {
        if (_authManager.Player == null)
        {
            throw new AuthFailureException(_authManager.EndReason);
        }

        return new RpcRequestDto(
            Guid.NewGuid().ToString(),
            runId,
            _authManager.Player.SessionId,
            saveVersion,
            payload);
    }

    private bool IsCurrentSession(RpcRequestDto request)
    {
        return _authManager.Player?.SessionId == request.SessionId;
    }

    // 응답 전에 로그아웃하거나 다른 계정으로 바뀌었으면 null을 돌려준다. 늦은 응답이 새 세션을 끝내거나 새 회차를 바꾸면 안 된다.
    private async UniTask<RpcResponseDto<TResult>> ExecuteAsync<TResult>(
        string rpcName, RpcRequestDto request, long? generation)
    {
        // 시작·조회와 달리 진행 중 거래는 요청을 만든 회차에만 보낸다.
        bool IsCurrentRun() => !generation.HasValue || generation == _runVersion.Generation;
        bool CanSend() => IsCurrentSession(request) && IsCurrentRun();

        // 회차가 같아도 제한 시간이 지난 시도는 인증 갱신이나 추가 전송을 시작하지 않는다.
        int expiredAttempts = 0;
        async UniTask<RpcResponseDto<TResult>> AttemptIfCurrentAsync(int attempt)
        {
            if (attempt != expiredAttempts || !CanSend())
            {
                return null;
            }
            try
            {
                return await AttemptAsync<TResult>(rpcName, request, false);
            }
            catch (RequestFailedException) when (attempt != expiredAttempts || !CanSend())
            {
                return null;
            }
        }

        try
        {
            // 재시도 버튼을 누르거나 인증 갱신이 끝났을 때 요청 주체가 달라질 수 있다.
            async UniTask<RpcResponseDto<TResult>> SendIfCurrentAsync()
            {
                if (!CanSend())
                {
                    return null;
                }

                try
                {
                    int attempt = expiredAttempts;
                    return await _authManager.CallWithSessionAsync(() => AttemptIfCurrentAsync(attempt));
                }
                catch (RequestFailedException) when (!CanSend())
                {
                    return null;
                }
            }

            RpcResponseDto<TResult> response = await _requestManager.ExecuteAsync(
                rpcName, SendIfCurrentAsync, () => expiredAttempts++);
            if (response == null || !IsCurrentSession(request))
            {
                return null;
            }

            await _authManager.ThrowIfSessionEndedAsync(response.ErrorCode);
            return response;
        }
        catch (Exception exception) when (exception is RequestAbandonedException or AuthFailureException)
        {
            // 서버에서 처리됐는지 알 수 없으므로 회차에 다시 들어갈 때 새로 불러온다. 이미 다른 세션이면 그 회차를 끊지 않는다.
            bool sameSession = _authManager.Player == null || IsCurrentSession(request);
            if (sameSession && IsCurrentRun())
            {
                Interrupt();
            }

            throw;
        }
    }

    private async UniTask<RpcResponseDto<TResult>> AttemptAsync<TResult>(string rpcName, RpcRequestDto request, bool isBackground)
    {
        Action<string, Exception> end = AttemptStarted?.Invoke(rpcName, request, isBackground);
        RpcResponseDto<TResult> response;
        try
        {
            response = await _gameRpcRepository.CallAsync<TResult>(rpcName, request);
        }
        catch (Exception exception)
        {
            end?.Invoke(null, exception);
            throw;
        }

        end?.Invoke(response.ErrorCode, null);
        return response;
    }

    private void Interrupt()
    {
        _runVersion.Clear();
        Interrupted?.Invoke();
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
