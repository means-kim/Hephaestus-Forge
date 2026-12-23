using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Cysharp.Threading.Tasks;
using NUnit.Framework;

public class AnalyticsNetworkTests
{
    private const string Rpc = "enhance_equipment";

    private double _nowMs;
    private string _participation;
    private FakeRepository _repository;
    private RequestStatusManager _status;
    private AnalyticsConsentManager _consent;
    private AnalyticsEventManager _events;
    private AnalyticsNetworkManager _network;
    private AnalyticsRunContext _run;

    [SetUp]
    public void SetUp()
    {
        _nowMs = 1000;
        _repository = new FakeRepository();
        _status = new RequestStatusManager();
        var requests = new AnalyticsRequestManager(_ => UniTask.CompletedTask);
        var player = new PlayerStateDto { SessionId = "session", Profile = new ProfileDto { LoginId = "tester" } };
        _consent = new AnalyticsConsentManager(_repository, requests, () =>
        {
            player.Analytics = new AnalyticsPreferenceDto
            {
                ParticipationStatus = _participation,
                NoticeVersion = AnalyticsPreference.NoticeVersion
            };
            return player;
        });
        _run = null;
        _events = new AnalyticsEventManager(_repository, requests, _consent, () => _run, GetUtcNow);
        _network = new AnalyticsNetworkManager(_events, _consent, _status, () => _nowMs, GetUtcNow);
        SignIn("accepted");
    }

    [Test]
    public void 참여_전_입력_차단은_빼고_이초_지연과_주어진_플레이_시간을_구분한다()
    {
        SignIn("declined");
        _status.Begin();
        _nowMs += 500;
        SignIn("accepted");
        _run = new AnalyticsRunContext("run", new PlayTimeDto { ElapsedMs = 1000, ActiveMs = 0 });
        Action<string, Exception> end = _network.StartAttempt(Rpc, CreateRequest(), false);
        _nowMs += 2000;
        end(null, null);
        _status.End();

        JsonElement sent = Flush().Single();
        JsonElement data = sent.GetProperty("data");
        Assert.That(data.TryGetProperty("input_block_ms", out _), Is.False);
        Assert.That(data.GetProperty("latency_ms").GetInt64(), Is.EqualTo(2000));
        Assert.That(sent.GetProperty("elapsed_ms").GetInt64(), Is.EqualTo(1000));
        Assert.That(sent.GetProperty("active_ms").GetInt64(), Is.Zero);
    }

    [Test]
    public void 응답한_요청은_시각과_실제_지연과_입력을_막은_시간을_남긴다()
    {
        RpcRequestDto request = CreateRequest();
        _status.Begin();
        _nowMs += 20;
        Action<string, Exception> end = _network.StartAttempt(Rpc, request, false);
        _nowMs += 2000;
        end(null, null);
        _nowMs += 5;
        _status.End();

        JsonElement sent = Flush().Single();
        Assert.That(sent.GetProperty("event_type").GetString(), Is.EqualTo("network_request"));
        Assert.That(sent.GetProperty("request_id").GetString(), Is.EqualTo(request.RequestId));
        Assert.That(sent.GetProperty("data").GetRawText(), Is.EqualTo(
            @"{""request_type"":""enhance_equipment"",""attempt_index"":1,""sent_at"":""2026-12-23T00:00:01.020Z"","
            + @"""received_at"":""2026-12-23T00:00:03.020Z"",""latency_ms"":2000,""response_code"":200,""is_success"":true,"
            + @"""is_timeout"":false,""retry_count"":0,""input_block_ms"":2025}"));
    }

    [Test]
    public void 시간_초과한_시도와_다시_보낸_시도를_같은_요청의_순번으로_나눈다()
    {
        RpcRequestDto request = CreateRequest();
        _status.Begin();
        Action<string, Exception> late = _network.StartAttempt(Rpc, request, false);
        _nowMs += 6000;
        Action<string, Exception> end = _network.StartAttempt(Rpc, request, false);
        // 먼저 보낸 요청의 응답이 늦게 와도 두 번째 시도의 결과로 쓰지 않는다.
        late(null, null);
        _nowMs += 100;
        end(null, null);
        _status.End();

        JsonElement[] sent = Data(Flush());
        Assert.That(sent.Select(data => data.GetProperty("attempt_index").GetInt32()), Is.EqualTo(new[] { 1, 2 }));
        Assert.That(sent.Select(data => data.GetProperty("retry_count").GetInt32()), Is.EqualTo(new[] { 0, 1 }));
        AssertUnanswered(sent[0], true, "NETWORK_TIMEOUT");
        Assert.That(sent[0].TryGetProperty("input_block_ms", out _), Is.False);
        Assert.That(sent[1].GetProperty("latency_ms").GetInt64(), Is.EqualTo(100));
        Assert.That(sent[1].GetProperty("input_block_ms").GetInt64(), Is.EqualTo(6100));
    }

    [Test]
    public void 다시_보내기를_기다리는_동안_온_늦은_응답도_시간_초과다()
    {
        _status.Begin();
        Action<string, Exception> end = _network.StartAttempt(Rpc, CreateRequest(), false);
        _nowMs += 5500;
        end(null, null);
        _status.End();
        AssertUnanswered(Data(Flush()).Single(), true, "NETWORK_TIMEOUT");
    }

    [Test]
    public void 서버에_닿지_못하면_시간_초과와_구분하고_수신_시각과_코드를_비운다()
    {
        Send(CreateRequest(), null, new RequestFailedException(RequestFailure.Transient, new Exception("host name")));
        AssertUnanswered(Data(Flush()).Single(), false, "NETWORK_ERROR");
        Assert.That(_repository.Sent[0].Payload.GetRawText(), Does.Not.Contain("host name"));
    }

    [Test]
    public void 거절은_응답을_받은_실패로_남기고_버전_충돌은_따로_알린다()
    {
        Send(CreateRequest(), RpcErrorCode.InsufficientGold, null);
        Send(CreateRequest(), RpcErrorCode.VersionConflict, null);
        JsonElement[] sent = Flush();
        Assert.That(Types(sent), Is.EqualTo(new[] { "network_request", "save_version_conflict", "network_request" }));
        JsonElement gold = sent[0].GetProperty("data");
        Assert.That(gold.GetProperty("is_success").GetBoolean(), Is.False);
        Assert.That(gold.GetProperty("response_code").GetInt32(), Is.EqualTo(200));
        Assert.That(gold.GetProperty("error_type").GetString(), Is.EqualTo("INSUFFICIENT_GOLD"));
        Assert.That(sent[1].GetProperty("data").GetProperty("request_type").GetString(), Is.EqualTo(Rpc));
        Assert.That(sent[1].GetProperty("request_id").GetString(), Is.EqualTo(sent[2].GetProperty("request_id").GetString()));
    }

    [TestCase("start_game", RpcErrorCode.InvalidGameState, false)]
    [TestCase("update_play_state", RpcErrorCode.RequestConflict, true)]
    [TestCase("update_play_state", RpcErrorCode.InvalidRequest, true)]
    public void 규칙과_도감과_시청_저장_거절은_해당_요청의_응답_실패만_남긴다(string rpcName, string errorCode, bool background)
    {
        RpcRequestDto request = CreateRequest();
        if (!background)
        {
            _status.Begin();
        }

        Action<string, Exception> end = _network.StartAttempt(rpcName, request, background);
        _nowMs += 40;
        end(errorCode, null);
        if (!background)
        {
            _status.End();
        }

        JsonElement[] sent = Flush();
        Assert.That(Types(sent), Is.EqualTo(new[] { "network_request" }));
        Assert.That(sent.Single().GetProperty("request_id").GetString(), Is.EqualTo(request.RequestId));
        JsonElement data = Data(sent).Single();
        AssertAnswered(data, 200, errorCode);
        Assert.That(data.GetProperty("request_type").GetString(), Is.EqualTo(rpcName));
        Assert.That(data.TryGetProperty("input_block_ms", out _), Is.EqualTo(!background));
    }

    [TestCase(400)]
    [TestCase(429)]
    [TestCase(503)]
    public void 서버가_HTTP_오류로_답하면_시간_초과와_구분하고_코드와_지연을_남긴다(int code)
    {
        SendFailed(CreateHttpFailure(code));
        AssertAnswered(Data(Flush()).Single(), code, "HTTP_ERROR");
    }

    [Test]
    public void 해석할_수_없는_응답은_정상_코드로_온_실패다()
    {
        SendFailed(new RequestFailedException(RequestFailure.Unexpected, new JsonException("raw body")));
        AssertAnswered(Data(Flush()).Single(), 200, "INVALID_RESPONSE");
        Assert.That(_repository.Sent[0].Payload.GetRawText(), Does.Not.Contain("raw body"));
    }

    [Test]
    public void 시간_초과한_요청의_늦은_인증_재전송은_다음_요청의_입력_차단을_가져가지_않는다()
    {
        RpcRequestDto previous = CreateRequest();
        _status.Begin();
        Action<string, Exception> expired = _network.StartAttempt(Rpc, previous, false);
        _nowMs += RequestPolicy.GetLimit(Rpc).TotalMilliseconds;
        _status.End();

        RpcRequestDto current = CreateRequest();
        _status.Begin();
        Action<string, Exception> end = _network.StartAttempt(Rpc, current, false);
        _nowMs += 50;
        expired(null, CreateHttpFailure(401));
        _network.RecordSessionRefreshed();
        _network.StartAttempt(Rpc, previous, false)(null, null);
        _nowMs += 100;
        end(null, null);
        _status.End();

        JsonElement[] sent = Flush().Where(item => item.GetProperty("event_type").GetString() == "network_request").ToArray();
        JsonElement[] old = Data(sent.Where(item => item.GetProperty("request_id").GetString() == previous.RequestId));
        Assert.That(old.Select(item => item.GetProperty("attempt_index").GetInt32()), Is.EqualTo(new[] { 1, 2 }));
        AssertUnanswered(old[0], true, "NETWORK_TIMEOUT");
        Assert.That(old[1].TryGetProperty("input_block_ms", out _), Is.False);
        JsonElement active = sent.Single(item => item.GetProperty("request_id").GetString() == current.RequestId).GetProperty("data");
        Assert.That(active.GetProperty("is_success").GetBoolean(), Is.True);
        Assert.That(active.GetProperty("input_block_ms").GetInt64(), Is.EqualTo(150));
    }

    [Test]
    public void 세션을_갱신하고_다시_보내면_만료된_시도와_갱신과_새_시도를_나눈다()
    {
        RpcRequestDto request = CreateRequest();
        _status.Begin();
        Action<string, Exception> expired = _network.StartAttempt(Rpc, request, false);
        _nowMs += 30;
        expired(null, CreateHttpFailure(401));
        _network.RecordSessionRefreshed();
        _nowMs += 70;
        _network.StartAttempt(Rpc, request, false)(null, null);
        _status.End();

        JsonElement[] sent = Flush();
        Assert.That(Types(sent), Is.EqualTo(new[] { "session_refreshed", "network_request", "network_request" }));
        JsonElement[] data = Data(sent.Skip(1));
        AssertAnswered(data[0], 401, "HTTP_ERROR");
        Assert.That(data.Select(item => item.GetProperty("attempt_index").GetInt32()), Is.EqualTo(new[] { 1, 2 }));
        Assert.That(data[0].TryGetProperty("input_block_ms", out _), Is.False);
        Assert.That(data[1].GetProperty("is_success").GetBoolean(), Is.True);
        Assert.That(data[1].GetProperty("input_block_ms").GetInt64(), Is.EqualTo(100));
    }

    [Test]
    public void 시간_초과_뒤_다시_보낸_요청이_충돌하면_두_시도와_충돌_한_번을_같은_요청으로_남긴다()
    {
        RpcRequestDto request = CreateRequest();
        _status.Begin();
        _network.StartAttempt(Rpc, request, false);
        _nowMs += 6000;
        _network.StartAttempt(Rpc, request, false)(RpcErrorCode.VersionConflict, null);
        _status.End();

        JsonElement[] sent = Flush();
        Assert.That(Types(sent), Is.EqualTo(new[] { "network_request", "save_version_conflict", "network_request" }));
        Assert.That(sent.Select(item => item.GetProperty("request_id").GetString()), Is.All.EqualTo(request.RequestId));
        AssertUnanswered(sent[0].GetProperty("data"), true, "NETWORK_TIMEOUT");
        JsonElement conflict = sent[2].GetProperty("data");
        Assert.That(conflict.GetProperty("is_timeout").GetBoolean(), Is.False);
        Assert.That(conflict.GetProperty("error_type").GetString(), Is.EqualTo(RpcErrorCode.VersionConflict));
    }

    [Test]
    public void 입력을_막지_않는_저장이_실패해도_연결이_끊긴_것으로_보지_않는다()
    {
        Action<string, Exception> end = _network.StartAttempt("update_play_state", CreateRequest(), true);
        end(null, new RequestFailedException(RequestFailure.Transient, new Exception()));
        JsonElement[] sent = Flush();
        Assert.That(Types(sent), Is.EqualTo(new[] { "network_request" }));
        AssertUnanswered(Data(sent).Single(), false, "NETWORK_ERROR");
    }

    [Test]
    public void 연결이_끊긴_채_계정이_바뀌면_이전_요청과_복구를_새_계정에_남기지_않는다()
    {
        _status.Begin();
        Action<string, Exception> late = _network.StartAttempt(Rpc, CreateRequest(), false);
        _nowMs += 6000;
        _status.AskRetryAsync().Forget();
        _status.ChooseRetry(false);
        _status.End();
        _network.StartAttempt("update_play_state", CreateRequest(), true);
        SignIn("accepted");
        late(null, null);

        Send(CreateRequest(), null, null);
        Assert.That(Types(Flush()), Is.EqualTo(new[] { "network_request" }));
    }

    [TestCase(false)]
    [TestCase(true)]
    public void 이전_세션에서_만든_요청이_늦게_시작해도_현재_계정에_남기지_않는다(bool background)
    {
        var previous = new RpcRequestDto("old", "old-run", "old-session", 1, null);
        Action<string, Exception> end = _network.StartAttempt(Rpc, previous, background);
        end?.Invoke(RpcErrorCode.VersionConflict, null);
        Send(CreateRequest(), null, null);
        JsonElement sent = Flush().Single();
        Assert.That(sent.GetProperty("event_type").GetString(), Is.EqualTo("network_request"));
        Assert.That(sent.GetProperty("request_id").GetString(), Is.Not.EqualTo("old"));
    }

    [TestCase("sync", null, 1)]
    [TestCase("sync", "INVALID_GAME_STATE", 0)]
    [TestCase("resume", null, 0)]
    public void 서버_상태로_다시_맞춘_불러오기만_재동기화로_남긴다(string mode, string errorCode, int expected)
    {
        Send(CreateRequest(new Dictionary<string, string> { { "mode", mode } }), errorCode, null, "load_game");
        Assert.That(Types(Flush()).Count(type => type == "state_resynchronized"), Is.EqualTo(expected));
    }

    [Test]
    public void 자동_재시도까지_응답이_없으면_끊김을_한_번_남기고_응답이_오면_복구를_남긴다()
    {
        RpcRequestDto request = CreateRequest();
        _status.Begin();
        for (int i = 0; i < 2; i++)
        {
            _network.StartAttempt(Rpc, request, false);
            _nowMs += 5000;
            _status.AskRetryAsync().Forget();
            _nowMs += 1000;
            _status.ChooseRetry(true);
        }

        Action<string, Exception> end = _network.StartAttempt(Rpc, request, false);
        end(null, null);
        _status.End();
        JsonElement[] sent = Flush();
        Assert.That(Types(sent), Is.EqualTo(new[]
        {
            "connection_lost", "network_request", "network_request", "connection_restored", "network_request"
        }));
        Assert.That(sent[3].GetProperty("data").GetProperty("duration_ms").GetInt64(), Is.EqualTo(7000));
        Assert.That(sent[4].GetProperty("data").GetProperty("attempt_index").GetInt32(), Is.EqualTo(3));
        Assert.That(sent[4].GetProperty("data").GetProperty("input_block_ms").GetInt64(), Is.EqualTo(12000));
    }

    [TestCase("enhance_final", null)]
    [TestCase("enhance_final", RpcErrorCode.InvalidGameState)]
    [TestCase("sell_equipment", null)]
    [TestCase("sell_equipment", RpcErrorCode.InvalidEquipment)]
    public void 최종_강화와_단건_판매는_재시도_첫_응답만_반영하고_뒤늦은_중복을_버린다(string rpcName, string error)
    {
        var payload = new Dictionary<string, Guid> { { "equipment_id", Guid.NewGuid() } };
        if (rpcName == "enhance_final")
        {
            payload.Add("attempt_id", Guid.NewGuid());
        }

        RpcRequestDto request = CreateRequest(payload);
        _status.Begin();
        Action<string, Exception> first = _network.StartAttempt(rpcName, request, false);
        _nowMs += RequestPolicy.GetLimit(rpcName).TotalMilliseconds + RequestPolicy.RetryDelays[0].TotalMilliseconds;
        Action<string, Exception> retry = _network.StartAttempt(rpcName, request, false);
        first(null, null);
        _nowMs += 100;
        retry(error, null);
        retry(RpcErrorCode.VersionConflict, null);
        _status.End();
        retry(null, null);

        JsonElement[] sent = Flush();
        Assert.That(Types(sent), Is.EqualTo(new[] { "network_request", "network_request" }));
        Assert.That(sent.Select(item => item.GetProperty("request_id").GetString()), Is.All.EqualTo(request.RequestId));
        JsonElement[] data = Data(sent);
        AssertUnanswered(data[0], true, "NETWORK_TIMEOUT");
        Assert.That(data.Select(item => item.GetProperty("attempt_index").GetInt32()), Is.EqualTo(new[] { 1, 2 }));
        Assert.That(data[1].GetProperty("is_success").GetBoolean(), Is.EqualTo(error == null));
        Assert.That(data[1].GetProperty("latency_ms").GetInt64(), Is.EqualTo(100));
        if (error != null)
        {
            AssertAnswered(data[1], 200, error);
        }
    }

    [TestCase("swap_equipment")]
    [TestCase("store_equipment")]
    public void 교체와_만석_판매_후_보관의_늦은_성공은_재전송과_이어하기에서_한_번만_센다(string rpcName)
    {
        RpcRequestDto trade = CreateRequest();
        _status.Begin();
        Action<string, Exception> late = _network.StartAttempt(rpcName, trade, false);
        _nowMs += RequestPolicy.GetLimit(rpcName).TotalMilliseconds + RequestPolicy.RetryDelays[0].TotalMilliseconds;
        Action<string, Exception> retry = _network.StartAttempt(rpcName, trade, false);
        _nowMs += 50;
        retry(null, null);
        _status.End();

        _network.StartAttempt("update_play_state", CreateRequest(), true)(null, null);
        Send(CreateRequest(new Dictionary<string, string> { { "mode", "resume" } }), null, null, "load_game");
        late(null, null);

        JsonElement[] sent = Flush();
        Assert.That(Types(sent), Is.EqualTo(Enumerable.Repeat("network_request", 4)));
        JsonElement[] data = Data(sent);
        Assert.That(data.Select(item => item.GetProperty("request_type").GetString()),
            Is.EqualTo(new[] { rpcName, rpcName, "update_play_state", "load_game" }));
        Assert.That(sent.Count(item => item.GetProperty("request_id").GetString() == trade.RequestId), Is.EqualTo(2));
        AssertUnanswered(data[0], true, "NETWORK_TIMEOUT");
        Assert.That(data[1].GetProperty("attempt_index").GetInt32(), Is.EqualTo(2));
        Assert.That(data[1].GetProperty("is_success").GetBoolean(), Is.True);
    }

    [TestCase("move_relic")]
    [TestCase("purchase_relic")]
    [TestCase("sell_equipment")]
    [TestCase("sell_equipment_batch")]
    [TestCase("move_storage_slot")]
    public void 거래를_다시_보내면_같은_요청의_두_시도와_한_번의_성공만_남긴다(string rpcName)
    {
        var rpc = new TradeRepository();
        var game = CreateGame(rpc);
        var trade = TradeAsync(game, rpcName);
        Assert.That(_status.Status, Is.EqualTo(RequestStatus.Failed));
        _nowMs += 300;
        _status.ChooseRetry(true);
        _nowMs += 100;
        rpc.Complete();
        Assert.That(trade.GetAwaiter().GetResult(), Is.True);
        Assert.That(rpc.Calls.Count, Is.EqualTo(2));
        Assert.That(rpc.Calls[1], Is.SameAs(rpc.Calls[0]));

        JsonElement[] sent = Flush();
        Assert.That(Types(sent), Is.EqualTo(new[] { "connection_lost", "network_request", "connection_restored", "network_request" }));
        JsonElement[] attempts = sent.Where(item => item.GetProperty("event_type").GetString() == "network_request").ToArray();
        Assert.That(attempts.Select(item => item.GetProperty("request_id").GetString()), Is.All.EqualTo(rpc.Calls[0].RequestId));
        JsonElement[] data = Data(attempts);
        Assert.That(data.Select(item => item.GetProperty("request_type").GetString()), Is.All.EqualTo(rpcName));
        Assert.That(data.Select(item => item.GetProperty("attempt_index").GetInt32()), Is.EqualTo(new[] { 1, 2 }));
        AssertUnanswered(data[0], false, "NETWORK_ERROR");
        Assert.That(data[1].GetProperty("is_success").GetBoolean(), Is.True);
        Assert.That(data[1].GetProperty("latency_ms").GetInt64(), Is.EqualTo(100));
    }

    [Test]
    public void 유물_이동_재전송_중_철회하면_늦은_성공은_저장에만_반영하고_다음_구매부터_남긴다()
    {
        var rpc = new TradeRepository();
        var game = CreateGame(rpc);
        var move = TradeAsync(game, "move_relic");
        _status.ChooseRetry(true);
        Assert.That(rpc.Calls.Count, Is.EqualTo(2));
        Assert.That(_consent.ChooseAsync(false).GetAwaiter().GetResult(), Is.True);
        Assert.That(_consent.ChooseAsync(true).GetAwaiter().GetResult(), Is.True);
        rpc.Complete();
        Assert.That(move.GetAwaiter().GetResult(), Is.True);
        Assert.That(_status.IsInputLocked, Is.False);
        Assert.That(Flush(), Is.Empty);
        Assert.That(_repository.Sent, Is.Empty);

        var purchase = TradeAsync(game, "purchase_relic");
        rpc.Complete();
        Assert.That(purchase.GetAwaiter().GetResult(), Is.True);
        Assert.That(rpc.Calls[2].ExpectedVersion, Is.EqualTo(2));
        JsonElement[] sent = Flush();
        Assert.That(Types(sent), Is.EqualTo(new[] { "network_request" }));
        Assert.That(sent[0].GetProperty("request_id").GetString(), Is.EqualTo(rpc.Calls[2].RequestId));
        Assert.That(Data(sent)[0].GetProperty("request_type").GetString(), Is.EqualTo("purchase_relic"));
        Assert.That(Data(sent)[0].GetProperty("attempt_index").GetInt32(), Is.EqualTo(1));
    }

    private async UniTask<bool> TradeAsync(GameRequestManager game, string rpcName)
    {
        switch (rpcName)
        {
            case "move_relic":
                return (await new RelicMoveRequest(game).SendAsync()).Success;
            case "purchase_relic":
                var slot = new ShopSlotDto { RelicId = "R07", SlotIndex = 0 };
                return (await new ShopRepository(game).PurchaseAsync(1, slot, null)).Success;
            case "sell_equipment":
                return (await new SellRepository(game).SellAsync(Guid.NewGuid())).Success;
            case "sell_equipment_batch":
                return (await new SellRepository(game).SellBatchAsync(new[] { Guid.NewGuid(), Guid.NewGuid() })).Success;
            case "move_storage_slot":
                return (await new StorageRepository(game).MoveAsync(0, 1, Guid.NewGuid(), null)).Success;
            default:
                throw new ArgumentOutOfRangeException(nameof(rpcName));
        }
    }

    private GameRequestManager CreateGame(TradeRepository rpc)
    {
        var requests = new RequestManager(_status);
        var auth = new AuthManager(new FakeAuthRepository(), null, requests);
        typeof(AuthManager).GetProperty(nameof(AuthManager.Player)).SetValue(auth, new PlayerStateDto { SessionId = "session" });
        var version = new RunVersion();
        version.Start("run", 1);
        return new GameRequestManager(rpc, auth, requests, version) { AttemptStarted = _network.StartAttempt };
    }

    [Test]
    public void 입력을_막지_않는_저장은_겹친_요청과_섞지_않는다()
    {
        _status.Begin();
        Action<string, Exception> endGame = _network.StartAttempt(Rpc, CreateRequest(), false);
        Action<string, Exception> endSave = _network.StartAttempt("update_play_state", CreateRequest(), true);
        _nowMs += 10;
        endGame(null, null);
        _status.End();
        _nowMs += 10;
        endSave(null, null);

        JsonElement[] sent = Data(Flush());
        Assert.That(sent.Select(data => data.GetProperty("latency_ms").GetInt64()), Is.EqualTo(new[] { 10, 20 }));
        Assert.That(sent.Select(data => data.GetProperty("attempt_index").GetInt32()), Is.EqualTo(new[] { 1, 1 }));
        Assert.That(sent[1].TryGetProperty("input_block_ms", out _), Is.False);
    }

    [TestCase("pending")]
    [TestCase("declined")]
    public void 참여하지_않으면_통신도_남기지_않는다(string status)
    {
        SignIn(status);
        Assert.That(_network.StartAttempt(Rpc, CreateRequest(), false), Is.Null);
        _network.RecordSessionRefreshed();
        Assert.That(Flush(), Is.Empty);
    }

    [Test]
    public void 요청을_기다리는_동안_철회하고_다시_참여하면_그_요청은_남기지_않는다()
    {
        _status.Begin();
        Action<string, Exception> end = _network.StartAttempt(Rpc, CreateRequest(), false);
        _consent.ChooseAsync(false).GetAwaiter().GetResult();
        _consent.ChooseAsync(true).GetAwaiter().GetResult();
        end(null, null);
        _status.End();
        Assert.That(Flush(), Is.Empty);
    }

    [Test]
    public void 재참여_후_재시도에_철회_전_늦은_응답과_입력_차단_시간을_섞지_않는다()
    {
        RpcRequestDto request = CreateRequest();
        _status.Begin();
        Action<string, Exception> previous = _network.StartAttempt(Rpc, request, false);
        _nowMs += RequestPolicy.GetLimit(Rpc).TotalMilliseconds;
        Assert.That(_consent.ChooseAsync(false).GetAwaiter().GetResult(), Is.True);
        _nowMs += RequestPolicy.RetryDelays[0].TotalMilliseconds;
        Assert.That(_network.StartAttempt(Rpc, request, false), Is.Null);
        _nowMs += RequestPolicy.GetLimit(Rpc).TotalMilliseconds + RequestPolicy.RetryDelays[1].TotalMilliseconds;
        Assert.That(_consent.ChooseAsync(true).GetAwaiter().GetResult(), Is.True);

        Action<string, Exception> current = _network.StartAttempt(Rpc, request, false);
        _nowMs += 500;
        previous(RpcErrorCode.VersionConflict, null);
        _nowMs += 1500;
        current(null, null);
        _status.End();

        JsonElement[] sent = Flush();
        Assert.That(Types(sent), Is.EqualTo(new[] { "network_request" }));
        Assert.That(sent.Single().GetProperty("request_id").GetString(), Is.EqualTo(request.RequestId));
        JsonElement data = Data(sent).Single();
        Assert.That(data.GetProperty("attempt_index").GetInt32(), Is.EqualTo(3));
        Assert.That(data.GetProperty("retry_count").GetInt32(), Is.EqualTo(2));
        Assert.That(data.GetProperty("is_success").GetBoolean(), Is.True);
        Assert.That(data.GetProperty("latency_ms").GetInt64(), Is.EqualTo(2000));
        Assert.That(data.TryGetProperty("input_block_ms", out _), Is.False);
    }

    [Test]
    public void 분석_전송은_통신_기록을_만들지_않는다()
    {
        _network.RecordSessionRefreshed();
        Assert.That(Types(Flush()), Is.EqualTo(new[] { "session_refreshed" }));
        Assert.That(_events.WaitingCount, Is.EqualTo(0));
    }

    private DateTime GetUtcNow()
    {
        return new DateTime(2026, 12, 23, 0, 0, 0, DateTimeKind.Utc).AddMilliseconds(_nowMs);
    }

    private void SignIn(string status)
    {
        _participation = status;
        _consent.SignIn();
    }

    private static RpcRequestDto CreateRequest(object payload = null)
    {
        return new RpcRequestDto(Guid.NewGuid().ToString(), "run", "session", 1, payload ?? new Dictionary<string, string>());
    }

    private void Send(RpcRequestDto request, string errorCode, Exception exception, string rpcName = Rpc)
    {
        _status.Begin();
        _network.StartAttempt(rpcName, request, false)(errorCode, exception);
        _status.End();
    }

    private void SendFailed(Exception exception)
    {
        _status.Begin();
        Action<string, Exception> end = _network.StartAttempt(Rpc, CreateRequest(), false);
        _nowMs += 40;
        end(null, exception);
        _status.End();
    }

    // 테스트 어셈블리는 Supabase DLL을 참조하지 않으므로 이름으로 만든다.
    private static RequestFailedException CreateHttpFailure(int code)
    {
        Type type = Type.GetType("Supabase.Postgrest.Exceptions.PostgrestException, Supabase.Postgrest", true);
        var exception = (Exception)Activator.CreateInstance(type, "failed");
        type.GetProperty("StatusCode").SetValue(exception, code);
        return new RequestFailedException(SupabaseRpc.ToFailure(code), exception);
    }

    private static void AssertAnswered(JsonElement data, int code, string errorType)
    {
        Assert.That(data.GetProperty("response_code").GetInt32(), Is.EqualTo(code));
        Assert.That(data.GetProperty("error_type").GetString(), Is.EqualTo(errorType));
        Assert.That(data.GetProperty("is_success").GetBoolean(), Is.False);
        Assert.That(data.GetProperty("is_timeout").GetBoolean(), Is.False);
        Assert.That(data.GetProperty("latency_ms").GetInt64(), Is.GreaterThan(0));
        Assert.That(data.TryGetProperty("received_at", out _), Is.True);
    }

    private JsonElement[] Flush()
    {
        _events.FlushAsync().GetAwaiter().GetResult();
        return _repository.Sent.SelectMany(request => request.Payload.GetProperty("events").EnumerateArray()).ToArray();
    }

    private static JsonElement[] Data(IEnumerable<JsonElement> events)
    {
        return events.Select(sent => sent.GetProperty("data")).ToArray();
    }

    private static string[] Types(IEnumerable<JsonElement> events)
    {
        return events.Select(sent => sent.GetProperty("event_type").GetString()).ToArray();
    }

    private static void AssertUnanswered(JsonElement data, bool isTimeout, string errorType)
    {
        Assert.That(data.GetProperty("is_success").GetBoolean(), Is.False);
        Assert.That(data.GetProperty("is_timeout").GetBoolean(), Is.EqualTo(isTimeout));
        Assert.That(data.GetProperty("error_type").GetString(), Is.EqualTo(errorType));
        foreach (string field in new[] { "received_at", "latency_ms", "response_code" })
        {
            Assert.That(data.TryGetProperty(field, out _), Is.False, field);
        }
    }

    // 슬롯 검사는 RelicTests가 담당한다. 여기서는 실제 이동 요청부터 재시도와 분석 기록까지 확인한다.
    private class RelicMoveRequest : RelicManager
    {
        public RelicMoveRequest(GameRequestManager game) : base(null, game, null)
        {
        }

        public UniTask<RpcResponseDto<MoveRelicResponseDto>> SendAsync() => SendMoveAsync(0, 1);
    }

    private class FakeAuthRepository : AuthRepository
    {
        public FakeAuthRepository() : base(null)
        {
        }

        public override DateTime? SessionExpiresAt => null;
    }

    private class TradeRepository : GameRpcRepository
    {
        public TradeRepository() : base(null)
        {
        }

        public List<RpcRequestDto> Calls { get; } = new();
        public Action Complete { get; private set; }

        public override UniTask<RpcResponseDto<TResult>> CallAsync<TResult>(string rpcName, RpcRequestDto request)
        {
            Calls.Add(request);
            if (Calls.Count == 1)
            {
                throw new RequestFailedException(RequestFailure.Unexpected, null);
            }

            var pending = new UniTaskCompletionSource<RpcResponseDto<TResult>>();
            Complete = () => pending.TrySetResult(new RpcResponseDto<TResult>
            {
                Success = true,
                SaveVersion = request.ExpectedVersion + 1
            });
            return pending.Task;
        }
    }

    private class FakeRepository : AnalyticsRepository
    {
        public FakeRepository() : base(null, null)
        {
        }

        public List<RpcRequestDto> Sent { get; } = new();

        public override UniTask<RpcResponseDto<AnalyticsPreferenceDto>> SaveParticipationAsync(RpcRequestDto request, Func<bool> canSend)
        {
            return UniTask.FromResult(new RpcResponseDto<AnalyticsPreferenceDto>
            {
                Success = true,
                Result = new AnalyticsPreferenceDto
                {
                    ParticipationStatus = request.Payload.GetProperty("status").GetString(),
                    NoticeVersion = AnalyticsPreference.NoticeVersion
                }
            });
        }

        public override UniTask<RpcResponseDto<AnalyticsReceiptDto>> SubmitEventsAsync(RpcRequestDto request, Func<bool> canSend)
        {
            Sent.Add(request);
            return UniTask.FromResult(new RpcResponseDto<AnalyticsReceiptDto>
            {
                Success = true,
                Result = new AnalyticsReceiptDto { Events = new List<AnalyticsEventReceiptDto>() }
            });
        }
    }
}
