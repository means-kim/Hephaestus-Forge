using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

public class AnalyticsErrorTests
{
    private const string ShopStack = "ShopManager.Buy (System.Int32 slot) (at Assets/01_Script/Shop/3.Manager/ShopManager.cs:10)\n";

    private double _nowMs;
    private PlayerStateDto _player;
    private RequestStatusManager _status;
    private RunManager _runManager;
    private EquipmentManager _equipments;
    private FakeAnalyticsRepository _repository;
    private AnalyticsConsentManager _consent;
    private AnalyticsEventManager _events;
    private RecordErrorUseCase _errors;

    [SetUp]
    public void SetUp()
    {
        _nowMs = 0;
        MasterDataManager masterData = EquipmentTestData.CreateMasterData();
        _status = new RequestStatusManager();
        var buffs = new BuffManager(_status, new BuffTimer(() => _nowMs));
        _equipments = new EquipmentManager(masterData);
        var currency = new CurrencyManager(masterData);
        var relics = new RelicManager(masterData, null, _status);
        var synergy = new SynergyManager(masterData, relics);
        var shop = new ShopManager(null, masterData, _status, currency, relics, synergy, buffs);
        var runState = new RunStateManager(currency, _equipments, relics, synergy, buffs, shop);
        var sell = new SellManager(null, masterData, _status, currency, _equipments, relics, buffs, shop, runState);
        var requests = new GameRequestManager(null, null, null, new RunVersion());
        var enhance = new EnhanceManager(
            null, masterData, requests, _status, currency, _equipments, buffs, sell, runState, () => _nowMs);
        _runManager = new RunManager(
            new FakeRunRepository(masterData.Rules.VersionId), new RunVersion(), masterData, requests, _status, buffs,
            enhance, runState);

        _repository = new FakeAnalyticsRepository();
        var analyticsRequests = new AnalyticsRequestManager(_ => UniTask.CompletedTask);
        _consent = new AnalyticsConsentManager(_repository, analyticsRequests, () => _player);
        _events = new AnalyticsEventManager(_repository, analyticsRequests, _consent, () => null, () => DateTime.UtcNow);
        _errors = new RecordErrorUseCase(_events, _consent, _runManager, _equipments, _status, () => _nowMs);
        SignIn("accepted");
    }

    [Test]
    public void 예외의_형식과_기능과_그때의_상태만_남긴다()
    {
        _runManager.StartAsync().GetAwaiter().GetResult();
        _events.Record(AnalyticsEventType.ShopOpen, null, null, null);
        _events.Record(AnalyticsEventType.SessionRefreshed, null, null, null);
        _errors.Execute("NullReferenceException: Object reference not set", ShopStack, "release");

        JsonElement sent = Flush().Last();
        Assert.That(sent.GetProperty("event_type").GetString(), Is.EqualTo("game_error"));
        Assert.That(sent.GetProperty("data").GetRawText(), Is.EqualTo(
            @"{""error_type"":""NullReferenceException"",""error_system"":""shop"",""game_state"":""playing"","
            + @"""current_level"":37,""network_state"":""idle"",""previous_action"":""shop_open"",""build_type"":""release""}"));
    }

    // 문구와 스택 어디에 있어도, 형식 이름 자리에 있어도 나가지 않아야 한다.
    [TestCase("ArgumentException: tester1 / Bearer eyJhbGciOi.secret-token / {\"password\":\"pw1234\"}")]
    [TestCase("tester1: secret-token pw1234")]
    [TestCase("tester1")]
    [TestCase("secret-token Exception: pw1234")]
    public void 로그인_ID와_토큰과_요청_본문은_보내지_않는다(string condition)
    {
        const string Stack = "Rethrow as Exception: tester1 ShopManager.pw1234 secret-token\ntester1.secret-token:pw1234 ()\n";
        _errors.Execute(condition, Stack, "release");
        Flush();
        string payload = _repository.Sent.Single().Payload.GetRawText();
        foreach (string secret in new[] { "tester1", "secret", "token", "pw1234", "password", "Bearer", "session-1" })
        {
            Assert.That(payload, Does.Not.Contain(secret));
        }

        Assert.That(Flush().Single().GetProperty("data").GetProperty("error_system").GetString(), Is.EqualTo("unknown"));
    }

    [TestCase("InvalidOperationException: x", "InvalidOperationException")]
    [TestCase("Exception", "Exception")]
    [TestCase("RuntimeError: unreachable", "RuntimeError")]
    [TestCase("한글Exception: x", "unknown")]
    [TestCase("AVeryLongNameThatTheServerWouldRejectException: x", "unknown")]
    [TestCase("", "unknown")]
    public void 예외_형식은_서버가_받는_이름만_쓴다(string condition, string expected)
    {
        Assert.That(AnalyticsErrorReader.ReadType(condition), Is.EqualTo(expected));
        Assert.That(expected, Does.Match("^[A-Za-z][A-Za-z0-9_-]{0,31}$"));
    }

    [TestCase("  at StorageManager+<SellAsync>d__5.MoveNext () [0x00000] in <000>:0 ", "storage")]
    [TestCase("RequestStatusManager.Begin ()\nSellManager.SellAsync ()", "sale")]
    [TestCase("UnityEngine.Object.Foo ()\nRequestStatusManager.Begin ()", "other")]
    [TestCase("Rethrow as RequestFailedException: ShopManager.x\nUnityEngine.Object.Foo ()", "unknown")]
    [TestCase("AnalyticsEventManager.Record ()\nShopManager.Buy ()", "analytics")]
    [TestCase("", "unknown")]
    public void 예외가_난_곳에_가장_가까운_기능을_고른다(string stackTrace, string expected)
    {
        Assert.That(AnalyticsErrorReader.ReadSystem(stackTrace), Is.EqualTo(expected));
    }

    [Test]
    public void 타이틀을_고르거나_세션이_끝난_것과_분석이_낸_오류는_남기지_않는다()
    {
        _errors.Execute("AuthFailureException: SessionReplaced", ShopStack, "release");
        _errors.Execute("TimeoutException: x", ShopStack + "Rethrow as RequestFailedException: Transient\n"
            + "Rethrow as RequestAbandonedException: Request abandoned\n", "release");
        _errors.Execute("Exception: x", "AnalyticsEventManager.SendAsync ()", "release");
        Assert.That(_events.WaitingCount, Is.EqualTo(0));
    }

    [Test]
    public void 계속_되풀이되는_오류는_한_건이고_멈췄다가_다시_나면_새로_남긴다()
    {
        for (int i = 0; i < 2000; i++)
        {
            _nowMs += 16;
            _errors.Execute("NullReferenceException: x", ShopStack, "release");
        }

        Assert.That(_events.WaitingCount, Is.EqualTo(1));
        _errors.Execute("ArgumentException: x", ShopStack, "release");
        Assert.That(_events.WaitingCount, Is.EqualTo(2));
        _nowMs += 10000;
        _errors.Execute("NullReferenceException: x", ShopStack, "release");
        Assert.That(_events.WaitingCount, Is.EqualTo(3));

        // 오류가 난 회차의 비율을 세므로 회차가 바뀌면 다시 남긴다.
        _runManager.StartAsync().GetAwaiter().GetResult();
        _errors.Execute("NullReferenceException: x", ShopStack, "release");
        Assert.That(_events.WaitingCount, Is.EqualTo(4));
    }

    [Test]
    public void 참여하지_않으면_남기지_않고_나중에_참여하면_그때부터_남긴다()
    {
        SignIn("declined");
        _errors.Execute("Exception: x", ShopStack, "release");
        Assert.That(_events.WaitingCount, Is.EqualTo(0));
        Assert.That(_consent.ChooseAsync(true).GetAwaiter().GetResult(), Is.True);
        _errors.Execute("Exception: x", ShopStack, "release");
        Assert.That(_events.WaitingCount, Is.EqualTo(1));
        JsonElement data = Flush().Single().GetProperty("data");
        Assert.That(data.GetProperty("game_state").GetString(), Is.EqualTo("outside_run"));
        Assert.That(data.TryGetProperty("previous_action", out _), Is.False);
        Assert.That(data.TryGetProperty("current_level", out _), Is.False);
    }

    // 유니티가 실제로 넘기는 로그 모양으로 확인한다.
    [Test]
    public void 유니티가_알린_예외만_받고_화면을_없애면_멈춘다()
    {
        var instance = new GameObject();
        try
        {
            instance.AddComponent<AnalyticsErrorBinder>().Initialize(_errors);
            LogAssert.Expect(LogType.Error, "plain error");
            Debug.LogError("plain error");
            LogException(new RequestAbandonedException(new TimeoutException("tester1")), "TimeoutException");
            Assert.That(_events.WaitingCount, Is.EqualTo(0));

            // 우리 코드에서 실제로 던진 예외다.
            Exception thrown = Assert.Throws<InvalidOperationException>(() =>
            {
                _status.Begin();
                _status.Begin();
            });
            LogException(thrown, "InvalidOperationException");
            FailAsync().Forget();
            LogAssert.Expect(LogType.Exception, new Regex("ArgumentException"));
            Assert.That(_events.WaitingCount, Is.EqualTo(2));
        }
        finally
        {
            // 에디터 모드에서는 유니티가 OnDestroy를 부르지 않는다.
            typeof(AnalyticsErrorBinder).GetMethod("OnDestroy", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(instance.GetComponent<AnalyticsErrorBinder>(), null);
            Object.DestroyImmediate(instance);
        }

        LogException(new FormatException("late"), "FormatException");
        JsonElement[] data = Flush().Select(sent => sent.GetProperty("data")).ToArray();
        Assert.That(data.Select(item => item.GetProperty("error_type").GetString()),
            Is.EqualTo(new[] { "InvalidOperationException", "ArgumentException" }));
        Assert.That(data[0].GetProperty("error_system").GetString(), Is.EqualTo("other"));
        Assert.That(data[0].GetProperty("network_state").GetString(), Is.EqualTo("waiting"));
        Assert.That(data[0].GetProperty("build_type").GetString(), Is.EqualTo("editor"));
    }

    private static async UniTaskVoid FailAsync()
    {
        await UniTask.CompletedTask;
        throw new ArgumentException("tester1");
    }

    private static void LogException(Exception exception, string type)
    {
        LogAssert.Expect(LogType.Exception, new Regex(type));
        Debug.LogException(exception);
    }

    private void SignIn(string status)
    {
        _player = new PlayerStateDto
        {
            SessionId = "session-1",
            Profile = new ProfileDto { LoginId = "tester1" },
            Analytics = new AnalyticsPreferenceDto { ParticipationStatus = status, NoticeVersion = AnalyticsPreference.NoticeVersion }
        };
        _consent.SignIn();
    }

    private JsonElement[] Flush()
    {
        _events.FlushAsync().GetAwaiter().GetResult();
        return _repository.Sent.SelectMany(request => request.Payload.GetProperty("events").EnumerateArray()).ToArray();
    }

    private class FakeRunRepository : RunRepository
    {
        private readonly string _balanceVersionId;
        private int _count;

        public FakeRunRepository(string balanceVersionId) : base(null)
        {
            _balanceVersionId = balanceVersionId;
        }

        public override UniTask<RpcResponseDto<RunEntryDto>> StartAsync(string executionId, RunVersion replaced)
        {
            string state = $@"{{""storage"":[null,null,null,null,null],
                ""active_equipment"":{{""instance_id"":""{Guid.NewGuid()}"",""current_level"":37}},
                ""buffs"":[],""run"":{{""forge_stage"":3}}}}";
            var run = new RunSummaryDto { RunId = $"run-{++_count}", Status = "in_progress", BalanceVersionId = _balanceVersionId };
            return UniTask.FromResult(new RpcResponseDto<RunEntryDto>
            {
                Success = true,
                SaveVersion = 1,
                Result = new RunEntryDto { Run = run },
                StateChanges = JsonDocument.Parse(state).RootElement
            });
        }
    }

    private class FakeAnalyticsRepository : AnalyticsRepository
    {
        public FakeAnalyticsRepository() : base(null, null)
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
