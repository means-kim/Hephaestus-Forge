using System;
using System.Collections;
using System.Text.Json;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEngine.TestTools;

// 이전 계정의 요청에 늦게 온 응답이 새로 로그인한 계정에 영향을 주지 않는지 확인한다.
public class GameRequestSessionTests
{
    private FakeAuthRepository _authRepository;
    private FakeRpcRepository _rpc;
    private AuthManager _auth;
    private RunVersion _version;
    private GameRequestManager _requests;
    private RequestStatusManager _status;
    private int _interrupted;
    private int _reloaded;
    private int _changed;

    [SetUp]
    public void SetUp()
    {
        _authRepository = new FakeAuthRepository();
        _rpc = new FakeRpcRepository();
        _status = new RequestStatusManager();
        var requestManager = new RequestManager(_status);
        _auth = new AuthManager(_authRepository, null, requestManager);
        _version = new RunVersion();
        _requests = new GameRequestManager(_rpc, _auth, requestManager, _version);
        _interrupted = _reloaded = _changed = 0;
        _requests.Interrupted += () => _interrupted++;
        _requests.StateChangesReceived += _ => _changed++;
        _requests.ReloadState = () =>
        {
            _reloaded++;
            return UniTask.CompletedTask;
        };
        SignIn("old", "run-old");
    }

    [UnityTest]
    public IEnumerator 계정을_바꾼_뒤_온_이전_응답은_새_세션을_바꾸지_않는다(
        [Values(null, RpcErrorCode.SessionReplaced, RpcErrorCode.VersionConflict)] string errorCode,
        [Values] bool isBackground) => UniTask.ToCoroutine(async () =>
    {
        UniTask<bool> request = isBackground
            ? _requests.SendBackgroundAsync("save_play_state", null)
            : SendAsync();
        SignIn("new", "run-new");
        _rpc.Complete(errorCode);

        Assert.That(await request, Is.False);
        Assert.That(_auth.Player.SessionId, Is.EqualTo("new"));
        Assert.That(_version.RunId, Is.EqualTo("run-new"));
        Assert.That(_version.SaveVersion, Is.EqualTo(1));
        Assert.That((_authRepository.SignOuts, _interrupted, _reloaded, _changed), Is.EqualTo((0, 0, 0, 0)));
    });

    [UnityTest]
    public IEnumerator 회차를_교체한_뒤_온_거절은_새_회차를_다시_불러오지_않는다(
        [Values(RpcErrorCode.VersionConflict, RpcErrorCode.SaveFailed)] string errorCode) => UniTask.ToCoroutine(async () =>
    {
        UniTask<bool> request = SendAsync();
        _version.Start("run-new", 1);
        _rpc.Complete(errorCode);

        Assert.That(await request, Is.False);
        Assert.That(_version.RunId, Is.EqualTo("run-new"));
        Assert.That(_version.SaveVersion, Is.EqualTo(1L));
        Assert.That((_interrupted, _reloaded, _changed), Is.EqualTo((0, 0, 0)));
    });

    [UnityTest]
    public IEnumerator 재시도_선택_전_회차가_바뀌면_이전_판매를_재전송하거나_새_회차를_끊지_않는다(
        [Values] bool retry, [Values(1, 7, 10)] int version) => UniTask.ToCoroutine(async () =>
    {
        _version.Start("A", 7);
        var pending = _requests.SendAsync<JsonElement>("sell_equipment", null);
        _rpc.Unexpected();
        Assert.That(_status.Status, Is.EqualTo(RequestStatus.Failed));

        string runId = version == 1 ? "B" : "A";
        _version.Clear();
        _version.Start(runId, version);
        _status.ChooseRetry(retry);
        _rpc.Complete(null);
        try
        {
            Assert.That(await pending, Is.Null);
        }
        catch (RequestAbandonedException) when (!retry)
        {
        }

        Assert.That((_version.RunId, _version.SaveVersion), Is.EqualTo((runId, (long?)version)));
        Assert.That((_rpc.Calls, _interrupted, _changed), Is.EqualTo((1, 0, 0)));
        Assert.That(_status.IsInputLocked, Is.False);
    });

    [UnityTest]
    public IEnumerator 같은_회차를_다시_불러오면_이전_응답과_갱신_재전송을_무시한다(
        [Values] bool refreshing, [Values(7, 10)] int version) => UniTask.ToCoroutine(async () =>
    {
        _version.Start("A", 7);
        var pending = SendAsync();
        if (refreshing)
        {
            _rpc.Unauthorized();
        }
        _version.Start("A", version);
        _authRepository.RefreshPending.TrySetResult();
        _rpc.Complete(null);
        Assert.That(await pending, Is.False);
        Assert.That(_version.SaveVersion, Is.EqualTo(version));
        Assert.That((_rpc.Calls, _interrupted, _changed, _reloaded), Is.EqualTo((1, 0, 0, 0)));
    });

    [UnityTest]
    public IEnumerator 회차_교체_전후의_인증_갱신으로_이전_거래를_다시_보내지_않는다(
        [Values] bool refreshing) => UniTask.ToCoroutine(async () =>
    {
        var pending = SendAsync();
        if (refreshing)
        {
            _rpc.Unauthorized();
        }
        _version.Start("B", 1);
        if (!refreshing)
        {
            _rpc.Unauthorized();
        }
        _authRepository.RefreshPending.TrySetResult();
        _rpc.Complete(null);
        Assert.That(await pending, Is.False);
        Assert.That(_authRepository.Refreshes, Is.EqualTo(refreshing ? 1 : 0));
        Assert.That((_rpc.Calls, _interrupted, _changed), Is.EqualTo((1, 0, 0)));
    });

    [UnityTest]
    public IEnumerator 인증_저장소의_갱신이나_로그아웃_중에는_새_인증을_시작하지_않는다(
        [Values] bool logout, [Values] bool registration) => UniTask.ToCoroutine(async () =>
    {
        UniTask signOut = UniTask.CompletedTask;
        UniTask<bool> request = UniTask.FromResult(false);
        if (logout)
        {
            _authRepository.SignOutPending = new UniTaskCompletionSource();
            signOut = _auth.SignOutAsync();
        }
        else
        {
            request = SendAsync();
            _rpc.Unauthorized();
        }

        try
        {
            if (registration)
            {
                await _auth.SignUpAsync("case02", "test");
            }
            else
            {
                await _auth.SignInAsync("case02", "test");
            }
            Assert.Fail("이전 인증 작업이 끝나기 전에 인증을 시작했습니다.");
        }
        catch (RequestFailedException error)
        {
            Assert.AreEqual(RequestFailure.Transient, error.Failure);
        }
        if (logout)
        {
            _authRepository.SignOutPending.TrySetResult();
            await signOut;
        }
        else
        {
            _authRepository.RefreshPending.TrySetResult();
            _rpc.Complete(null);
            Assert.IsTrue(await request);
        }
    });

    [UnityTest]
    public IEnumerator 계정_변경_뒤_이전_요청을_갱신하거나_다시_보내지_않는다([Values] bool manual) => UniTask.ToCoroutine(async () =>
    {
        UniTask<bool> pending = SendAsync();
        if (manual)
        {
            _rpc.Unexpected();
        }

        SignIn("new", "run-new");
        if (manual)
        {
            _status.ChooseRetry(true);
        }
        else
        {
            _rpc.Unauthorized();
        }

        Assert.That(_authRepository.Refreshes, Is.Zero);
        Assert.That(_rpc.Calls, Is.EqualTo(1));
        Assert.That(await pending, Is.False);
        Assert.That(_auth.Player.SessionId, Is.EqualTo("new"));
    });

    [UnityTest]
    public IEnumerator 이전_인증_갱신_완료가_새_세션에_영향을_주지_않는다([Values] bool denied) => UniTask.ToCoroutine(async () =>
    {
        int refreshed = 0;
        _auth.SessionRefreshed += () => refreshed++;
        UniTask<bool> pending = SendAsync();
        _rpc.Unauthorized();
        Assert.That(_authRepository.Refreshes, Is.EqualTo(1));
        SignIn("new", "run-new");
        if (denied)
        {
            _authRepository.RefreshPending.TrySetException(new AuthFailureException(AuthFailure.SessionExpired));
        }
        else
        {
            _authRepository.RefreshPending.TrySetResult();
        }

        Assert.That(_rpc.Calls, Is.EqualTo(1));
        Assert.That(await pending, Is.False);
        Assert.That(_auth.Player.SessionId, Is.EqualTo("new"));
        Assert.That((refreshed, _interrupted), Is.EqualTo((0, 0)));
    });

    [UnityTest]
    public IEnumerator 만료된_시도의_인증_응답은_성공한_거래를_다시_보내지_않는다(
        [Values] bool refreshing) => UniTask.ToCoroutine(async () =>
    {
        string rpc = refreshing ? "enhance_equipment" : "sell_equipment";
        var pending = _requests.SendAsync<JsonElement>(rpc, null);
        Action unauthorized = _rpc.Unauthorized;
        if (refreshing)
        {
            unauthorized();
        }

        await UniTask.WaitUntil(() => _rpc.Calls == 2).Timeout(TimeSpan.FromSeconds(15), DelayType.Realtime);
        _rpc.Complete(null);
        Assert.That((await pending).Success, Is.True);
        if (!refreshing)
        {
            unauthorized();
        }
        _authRepository.RefreshPending.TrySetResult();
        await UniTask.Yield();
        Assert.That(_authRepository.Refreshes, Is.EqualTo(refreshing ? 1 : 0));
        Assert.That((_rpc.Calls, _changed, _interrupted), Is.EqualTo((2, 1, 0)));
        Assert.That(_status.IsInputLocked, Is.False);
    });

    [UnityTest]
    public IEnumerator 주기_저장_제한_뒤_끝난_인증_갱신은_이전_요청을_재전송하지_않는다() => UniTask.ToCoroutine(async () =>
    {
        var saving = _requests.SendBackgroundAsync("update_play_state", null);
        _rpc.Unauthorized();
        Assert.That(_authRepository.Refreshes, Is.EqualTo(1));
        Assert.That(await saving, Is.False);
        var next = _requests.SendBackgroundAsync("update_play_state", null);
        _rpc.Complete(null);
        Assert.That(await next, Is.True);
        _authRepository.RefreshPending.TrySetResult();
        Assert.That(_rpc.Calls, Is.EqualTo(2));
    });

    [UnityTest]
    public IEnumerator 주기_저장은_요청한_회차에서만_성공을_알린다([Values] bool replace) => UniTask.ToCoroutine(async () =>
    {
        var saving = _requests.SendBackgroundAsync("update_play_state", null);
        if (replace)
        {
            _version.Start("run-new", 1);
        }
        _rpc.Complete(null);
        Assert.That(await saving, Is.EqualTo(!replace));
        Assert.That(_version.SaveVersion, Is.EqualTo(1L));
    });

    [UnityTest]
    public IEnumerator 같은_회차_재진입_전에_시작한_주기_저장은_재전송하거나_성공을_알리지_않는다(
        [Values("success", "unauthorized", "refreshing")] string stage) => UniTask.ToCoroutine(async () =>
    {
        _version.Start("A", 7);
        var saving = _requests.SendBackgroundAsync("update_play_state", null);
        if (stage == "refreshing")
        {
            _rpc.Unauthorized();
        }
        _version.Clear();
        _version.Start("A", 7);
        if (stage == "unauthorized")
        {
            _rpc.Unauthorized();
        }
        _authRepository.RefreshPending.TrySetResult();
        _rpc.Complete(null);
        Assert.That(await saving, Is.False);
        Assert.That(_authRepository.Refreshes, Is.EqualTo(stage == "refreshing" ? 1 : 0));
        Assert.That((_rpc.Calls, _interrupted, _changed), Is.EqualTo((1, 0, 0)));
        Assert.That(_version.SaveVersion, Is.EqualTo(7L));
    });

    [UnityTest]
    public IEnumerator 주기_저장의_로그아웃_대기_중_시작된_세션은_중단하지_않는다() => UniTask.ToCoroutine(async () =>
    {
        _authRepository.SignOutPending = new UniTaskCompletionSource();
        var saving = _requests.SendBackgroundAsync("update_play_state", null);
        _rpc.Complete(RpcErrorCode.SessionReplaced);
        Assert.That(_authRepository.SignOuts, Is.EqualTo(1));
        SignIn("new", "run-new");
        _authRepository.SignOutPending.TrySetResult();
        Assert.That(await saving, Is.False);
        Assert.That(_interrupted, Is.Zero);
        Assert.That(_version.RunId, Is.EqualTo("run-new"));
    });

    [UnityTest]
    public IEnumerator 갱신_한도만_넘은_경우_회차를_유지하고_다음_저장을_허용한다(
        [Values(AuthFailure.TooManyRequests, AuthFailure.SessionExpired)] AuthFailure failure) => UniTask.ToCoroutine(async () =>
    {
        var saving = _requests.SendBackgroundAsync("update_play_state", null);
        _rpc.Unauthorized();
        _authRepository.RefreshPending.TrySetException(new AuthFailureException(failure));

        Assert.That(await saving, Is.False);
        Assert.That((_rpc.Calls, _authRepository.Refreshes), Is.EqualTo((1, 1)));
        if (failure == AuthFailure.SessionExpired)
        {
            Assert.That(_auth.Player, Is.Null);
            Assert.That(_interrupted, Is.EqualTo(1));
            return;
        }

        Assert.That((_auth.Player.SessionId, _version.RunId, _interrupted), Is.EqualTo(("old", "run-old", 0)));
        var next = _requests.SendBackgroundAsync("update_play_state", null);
        _rpc.Complete(null);
        Assert.That(await next, Is.True);
        Assert.That((_rpc.Calls, _authRepository.Refreshes), Is.EqualTo((2, 1)));
    });

    [UnityTest]
    public IEnumerator 현재_회차의_버전_충돌은_한_번_다시_불러온다() => UniTask.ToCoroutine(async () =>
    {
        UniTask<bool> request = SendAsync();
        _rpc.Complete(RpcErrorCode.VersionConflict);

        Assert.That(await request, Is.True);
        Assert.That((_interrupted, _reloaded, _changed), Is.EqualTo((0, 1, 0)));
    });

    [UnityTest]
    public IEnumerator 계정을_바꾼_뒤_온_회차_응답은_포기한_요청이_된다() => UniTask.ToCoroutine(async () =>
    {
        UniTask<RpcResponseDto<JsonElement>> request = _requests.EnterAsync<JsonElement>("load_game", null, null, null);
        SignIn("new", "run-new");
        _rpc.Complete(null);

        bool isAbandoned = false;
        try
        {
            await request;
        }
        catch (RequestAbandonedException)
        {
            isAbandoned = true;
        }

        Assert.That(isAbandoned, Is.True);
        Assert.That((_version.RunId, _interrupted), Is.EqualTo(("run-new", 0)));
    });

    [UnityTest]
    public IEnumerator 지금_세션이_끝났다는_응답은_로그아웃하고_회차를_멈춘다() => UniTask.ToCoroutine(async () =>
    {
        UniTask<bool> request = SendAsync();
        _rpc.Complete(RpcErrorCode.SessionReplaced);

        bool isEnded = false;
        try
        {
            await request;
        }
        catch (AuthFailureException)
        {
            isEnded = true;
        }

        Assert.That(isEnded, Is.True);
        Assert.That((_auth.Player, _authRepository.SignOuts, _interrupted), Is.EqualTo(((PlayerStateDto)null, 1, 1)));
    });

    [UnityTest]
    public IEnumerator 지금_세션의_성공은_저장_버전을_올린다() => UniTask.ToCoroutine(async () =>
    {
        UniTask<bool> request = SendAsync();
        _rpc.Complete(null);

        Assert.That(await request, Is.True);
        Assert.That((_version.SaveVersion, _changed), Is.EqualTo(((long?)9, 1)));
    });

    private async UniTask<bool> SendAsync()
    {
        return await _requests.SendAsync<JsonElement>("enhance", null) != null;
    }

    private void SignIn(string sessionId, string runId)
    {
        typeof(AuthManager).GetProperty(nameof(AuthManager.Player))
            .SetValue(_auth, new PlayerStateDto { SessionId = sessionId });
        _version.Start(runId, 1);
    }

    private class FakeAuthRepository : AuthRepository
    {
        public FakeAuthRepository() : base(null)
        {
        }

        public int SignOuts { get; private set; }
        public UniTaskCompletionSource SignOutPending { get; set; }
        public UniTaskCompletionSource RefreshPending { get; } = new();
        public int Refreshes { get; private set; }

        public override UniTask RefreshSessionAsync()
        {
            Refreshes++;
            return RefreshPending.Task;
        }

        public override DateTime? SessionExpiresAt => null;

        public override UniTask SignOutAsync()
        {
            SignOuts++;
            return SignOutPending?.Task ?? UniTask.CompletedTask;
        }
    }

    // 시험에서 정한 순간에 응답한다.
    private class FakeRpcRepository : GameRpcRepository
    {
        private Action<string> _complete;
        public Action Unauthorized { get; private set; }
        public Action Unexpected { get; private set; }
        public int Calls { get; private set; }

        public FakeRpcRepository() : base(null)
        {
        }

        public void Complete(string errorCode)
        {
            _complete(errorCode);
        }

        public override UniTask<RpcResponseDto<TResult>> CallAsync<TResult>(string rpcName, RpcRequestDto request)
        {
            var source = new UniTaskCompletionSource<RpcResponseDto<TResult>>();
            Calls++;
            Unauthorized = () => source.TrySetException(new RequestFailedException(RequestFailure.Unauthorized, null));
            Unexpected = () => source.TrySetException(new RequestFailedException(RequestFailure.Unexpected, null));
            _complete = errorCode => source.TrySetResult(new RpcResponseDto<TResult>
            {
                Success = errorCode == null,
                ErrorCode = errorCode,
                SaveVersion = 9
            });
            return source.Task;
        }
    }
}
