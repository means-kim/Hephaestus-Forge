using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text.Json;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEngine.TestTools;

public class SaveRequestLifecycleTests
{
    // 타이틀에서 A의 저장 조회가 끝나기 전에 B가 로그인한 경우를 재현한다.
    [UnityTest]
    public IEnumerator PreviousLoginCannotRetryLoad(
        [Values(RequestFailure.Unauthorized, RequestFailure.Unexpected)] RequestFailure failure)
        => UniTask.ToCoroutine(async () =>
    {
        var status = new RequestStatusManager();
        var session = new Session();
        var manager = new RequestManager(status);
        var auth = new AuthManager(session, null, manager);
        void Login(string id) => typeof(AuthManager).GetProperty(nameof(AuthManager.Player))
            .SetValue(auth, new PlayerStateDto { SessionId = id });
        Login("A");
        var rpc = new LoadRpc();
        var version = new RunVersion();
        var game = new GameRequestManager(rpc, auth, manager, version);
        int interruptions = 0;
        game.Interrupted += () => interruptions++;
        var pending = game.EnterAsync<RunEntryDto>("load_game", null, null, new { mode = "check" });
        Login("B");
        version.Start("B-run", 7);
        rpc.First.TrySetException(new RequestFailedException(failure, null));
        bool askedRetry = status.Status == RequestStatus.Failed;
        if (askedRetry)
        {
            new RequestStatusUseCase(status).Retry();
        }
        try
        {
            await pending;
            Assert.Fail("다른 계정의 저장 조회가 성공했습니다.");
        }
        catch (RequestAbandonedException)
        {
            Assert.AreEqual("B", auth.Player?.SessionId);
            Assert.AreEqual(("B-run", (long?)7), (version.RunId, version.SaveVersion));
            Assert.Zero(interruptions);
            Assert.Zero(session.Refreshes);
            Assert.IsFalse(askedRetry);
            Assert.AreEqual(1, rpc.Attempts);
            Assert.AreEqual(RequestStatus.Idle, status.Status);
            Assert.IsFalse(status.IsInputLocked);
        }
    });

    private sealed class LoadRpc : GameRpcRepository
    {
        public LoadRpc() : base(null)
        {
        }

        public int Attempts { get; private set; }
        public UniTaskCompletionSource<RpcResponseDto<RunEntryDto>> First { get; } = new();

        public override UniTask<RpcResponseDto<T>> CallAsync<T>(string rpcName, RpcRequestDto request)
        {
            if (++Attempts == 1)
            {
                return (UniTask<RpcResponseDto<T>>)(object)First.Task;
            }
            return UniTask.FromResult(new RpcResponseDto<T> { Success = true, RequestId = request.RequestId });
        }
    }

    // #257의 도감 저장 역순 도착을 클라이언트에서 재현한다.
    [UnityTest]
    public IEnumerator LateUnauthorizedCannotResendOlderBookmark() => UniTask.ToCoroutine(async () =>
    {
        var manager = new RequestManager(new RequestStatusManager());
        var auth = new AuthManager(new Session(), null, manager);
        typeof(AuthManager).GetProperty(nameof(AuthManager.Player))
            .SetValue(auth, new PlayerStateDto { SessionId = "same" });
        var rpc = new BookmarkRpc();
        var version = new RunVersion();
        version.Start("run", 7);
        var saves = CodexRepository.FromPlayState(new PlayStateRepository(
            new GameRequestManager(rpc, auth, manager, version)));
        Assert.IsFalse(await saves.SaveAsync(new CodexProgressDto { LastCategory = "equipment" }));
        Assert.IsTrue(await saves.SaveAsync(new CodexProgressDto { LastCategory = "relic" }));
        Assert.AreEqual(2, rpc.Sent.Count);

        // 인증 서버를 호출하지 않고 이미 진행 중인 갱신의 완료 시점만 제어한다.
        var refresh = new UniTaskCompletionSource();
        typeof(AuthManager).GetField("_refreshing", BindingFlags.Instance | BindingFlags.NonPublic)
            .SetValue(auth, refresh.Task);
        typeof(AuthManager).GetField("_refreshOwner", BindingFlags.Instance | BindingFlags.NonPublic)
            .SetValue(auth, auth.Player);
        rpc.First.TrySetException(new RequestFailedException(RequestFailure.Unauthorized, null));
        refresh.TrySetResult();
        await UniTask.Yield();
        CollectionAssert.AreEqual(new[] { "equipment", "relic" }, rpc.Sent);
    });

    private sealed class BookmarkRpc : GameRpcRepository
    {
        public BookmarkRpc() : base(null)
        {
        }

        public List<string> Sent { get; } = new();
        public UniTaskCompletionSource<RpcResponseDto<JsonElement>> First { get; } = new();

        public override UniTask<RpcResponseDto<T>> CallAsync<T>(string rpcName, RpcRequestDto request)
        {
            Assert.AreEqual("update_play_state", rpcName);
            Sent.Add(request.Payload.GetProperty("codex").GetProperty("last_category").GetString());
            if (Sent.Count == 1)
            {
                return (UniTask<RpcResponseDto<T>>)(object)First.Task;
            }
            return UniTask.FromResult(new RpcResponseDto<T> { Success = true, RequestId = request.RequestId });
        }
    }

    [UnityTest]
    public IEnumerator ExpiredAttemptsCannotUnlockNextRequest() => UniTask.ToCoroutine(async () =>
    {
        Assert.AreEqual(TimeSpan.FromSeconds(1), RequestPolicy.DelayNotice);
        // 세 제한 시간을 동시에 기다려 전체 시험 시간을 가장 긴 제한 한 번으로 줄인다.
        await UniTask.WhenAll(
            CheckDeadlineAsync("sell_equipment", 5, false),
            CheckDeadlineAsync("reset_game_data", 10, true),
            CheckDeadlineAsync("load_game", 15, false));
    });

    private static async UniTask CheckDeadlineAsync(string rpc, int seconds, bool cancel)
    {
        var limit = RequestPolicy.GetLimit(rpc);
        Assert.AreEqual(TimeSpan.FromSeconds(seconds), limit);
        var status = new RequestStatusManager();
        var manager = new RequestManager(status);
        int notices = 0;
        status.Changed += state =>
        {
            if (state == RequestStatus.Delayed)
            {
                notices++;
            }
        };
        var late = new UniTaskCompletionSource<int>();
        var pending = manager.ExecuteOnceAsync(limit, () => late.Task);
        Assert.AreEqual(RequestStatus.Waiting, status.Status);
        try
        {
            await pending;
            Assert.Fail(rpc);
        }
        catch (RequestFailedException failure)
        {
            Assert.AreEqual(RequestFailure.Transient, failure.Failure);
            Assert.IsInstanceOf<TimeoutException>(failure.InnerException);
        }
        Assert.AreEqual(1, notices);
        Assert.AreEqual(RequestStatus.Idle, status.Status);

        var current = new UniTaskCompletionSource<int>();
        var retry = manager.ExecuteOnceAsync(limit, () => current.Task);
        if (cancel)
        {
            late.TrySetCanceled();
        }
        else
        {
            late.TrySetResult(1);
        }
        Assert.AreEqual(RequestStatus.Waiting, status.Status);
        Assert.IsTrue(status.IsInputLocked);
        current.TrySetResult(2);
        Assert.AreEqual(2, await retry);
        Assert.AreEqual(RequestStatus.Idle, status.Status);
        Assert.IsFalse(status.IsInputLocked);
        Assert.AreEqual(1, notices);
    }

    [UnityTest]
    public IEnumerator RetryAfterResetLosesSession(
        [Values(RpcErrorCode.AuthRequired, RpcErrorCode.SessionReplaced)] string code,
        [Values] bool signedInAgain) => UniTask.ToCoroutine(async () =>
    {
        var status = new RequestStatusManager();
        var manager = new RequestManager(status);
        var auth = new AuthManager(new Session(), null, manager);
        void Login(string id) => typeof(AuthManager).GetProperty(nameof(AuthManager.Player))
            .SetValue(auth, new PlayerStateDto { SessionId = id });
        Login("original");
        var rpc = new ResetRpc(code);
        var version = new RunVersion();
        version.Start("run", 3);
        var requests = new GameRequestManager(rpc, auth, manager, version);
        double now = 0;
        var screen = new SaveScreenManager(new SaveResetRepository(requests.EnterAsync<SaveResetDto>),
            status, version, () => auth.Player?.SessionId, () => true, () => now);
        int logins = 0;
        screen.RequireLogin += () => logins++;
        screen.Warn();
        screen.BeginHold();
        now = 3;
        var pending = screen.TickAsync();
        Assert.AreEqual(RequestStatus.Failed, status.Status);
        Assert.AreEqual(SaveScreenState.Sending, screen.State);
        screen.Cancel();
        screen.Confirm();
        Assert.IsTrue(status.IsInputLocked);
        new RequestStatusUseCase(status).Retry();
        await pending;

        Assert.AreEqual(2, rpc.Attempts);
        Assert.IsNull(auth.Player);
        Assert.AreEqual(RequestStatus.Idle, status.Status);
        Assert.AreEqual(SaveScreenState.Unknown, screen.State);
        Assert.Zero(logins);
        if (signedInAgain)
        {
            Login("other");
        }
        screen.Confirm();
        screen.Confirm();
        Assert.AreEqual(signedInAgain ? 0 : 1, logins);
        Assert.AreEqual(SaveScreenState.Closed, screen.State);
    });

    private sealed class Session : AuthRepository
    {
        public Session() : base(null)
        {
        }

        public override DateTime? SessionExpiresAt => null;
        public override UniTask SignOutAsync() => UniTask.CompletedTask;
        public int Refreshes { get; private set; }

        public override UniTask RefreshSessionAsync()
        {
            Refreshes++;
            throw new AuthFailureException(AuthFailure.SessionExpired);
        }
    }

    private sealed class ResetRpc : GameRpcRepository
    {
        private readonly string _code;
        private RpcRequestDto _first;

        public ResetRpc(string code) : base(null)
        {
            _code = code;
        }

        public int Attempts { get; private set; }

        public override UniTask<RpcResponseDto<T>> CallAsync<T>(string rpcName, RpcRequestDto request)
        {
            Assert.AreEqual("reset_game_data", rpcName);
            Attempts++;
            if (_first == null)
            {
                // 자동 대기 없이 수동 재시도 선택으로 진입한다.
                _first = request;
                throw new RequestFailedException(RequestFailure.Unexpected, null);
            }
            Assert.AreEqual(_first.RequestId, request.RequestId);
            Assert.AreEqual(_first.Payload.GetRawText(), request.Payload.GetRawText());
            return UniTask.FromResult(new RpcResponseDto<T> { RequestId = request.RequestId, ErrorCode = _code });
        }
    }
}
