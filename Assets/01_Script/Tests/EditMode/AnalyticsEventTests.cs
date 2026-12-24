using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;
using Cysharp.Threading.Tasks;
using NUnit.Framework;

public class AnalyticsEventTests
{
    private const string MigrationPath = "supabase/migrations/20261223110000_analytics_events.sql";

    private PlayerStateDto _player;
    private FakeRepository _repository;
    private AnalyticsConsentManager _consent;
    private AnalyticsEventManager _events;
    private AnalyticsRunContext _run;
    private int _delays;

    [SetUp]
    public void SetUp()
    {
        _delays = 0;
        _run = null;
        _repository = new FakeRepository();
        var requests = new AnalyticsRequestManager(_ =>
        {
            _delays++;
            return UniTask.CompletedTask;
        });
        _consent = new AnalyticsConsentManager(_repository, requests, () => _player);
        _events = new AnalyticsEventManager(
            _repository, requests, _consent, () => _run, () => new DateTime(2026, 12, 23, 1, 2, 3, 456, DateTimeKind.Utc));
    }

    [TestCase("pending")]
    [TestCase("declined")]
    public void 참여하지_않으면_이벤트를_만들지도_보내지도_않는다(string status)
    {
        SignIn(status);
        Record(100);
        Flush();
        Assert.That(_events.WaitingCount, Is.EqualTo(0));
        Assert.That(_repository.Sent, Is.Empty);
    }

    [Test]
    public void 참여를_저장하는_동안_생긴_이벤트는_나중에도_남기지_않는다()
    {
        SignIn("pending");
        _repository.HeldParticipation = new UniTaskCompletionSource<RpcResponseDto<AnalyticsPreferenceDto>>();
        UniTask<bool> choosing = _consent.ChooseAsync(true);
        Record(5);
        _repository.HeldParticipation.TrySetResult(FakeRepository.Saved("accepted"));
        Assert.That(choosing.GetAwaiter().GetResult(), Is.True);
        Assert.That(_events.WaitingCount, Is.EqualTo(0));

        Record(1);
        Assert.That(_events.WaitingCount, Is.EqualTo(1));
    }

    [Test]
    public void 서른_건이_모이면_보내고_나머지는_남긴다()
    {
        SignIn("accepted");
        Record(29);
        Assert.That(_repository.Sent, Is.Empty);
        Assert.That(_events.WaitingCount, Is.EqualTo(29));

        Record(2);
        Assert.That(Sizes(), Is.EqualTo(new[] { 30 }));
        Assert.That(_events.WaitingCount, Is.EqualTo(1));

        Flush();
        Assert.That(Sizes(), Is.EqualTo(new[] { 30, 1 }));
        Assert.That(_events.WaitingCount, Is.EqualTo(0));
        Assert.That(Sequences(0).Concat(Sequences(1)), Is.EqualTo(Enumerable.Range(1, 31)));
    }

    [Test]
    public void 이벤트에_회차와_시간을_붙이고_쓰지_않는_필드와_계정_정보는_넣지_않는다()
    {
        SignIn("accepted");
        _run = new AnalyticsRunContext("run", new PlayTimeDto { ElapsedMs = 900, ActiveMs = 500 });
        _events.Record(AnalyticsEventType.InventoryClose, null, new AnalyticsEventDataDto { DurationMs = 1500 }, null);
        _run = null;
        _events.Record(AnalyticsEventType.ReturnTitle, null, null, null);
        Flush();

        JsonElement[] sent = Events(0);
        Assert.That(sent[0].GetProperty("event_type").GetString(), Is.EqualTo("inventory_close"));
        Assert.That(sent[0].GetProperty("occurred_at").GetString(), Is.EqualTo("2026-12-23T01:02:03.456Z"));
        Assert.That(sent[0].GetProperty("run_id").GetString(), Is.EqualTo("run"));
        Assert.That(sent[0].GetProperty("elapsed_ms").GetInt64(), Is.EqualTo(900));
        Assert.That(sent[0].GetProperty("active_ms").GetInt64(), Is.EqualTo(500));
        Assert.That(sent[0].GetProperty("data").GetRawText(), Is.EqualTo(@"{""duration_ms"":1500}"));
        Assert.That(sent[1].GetProperty("run_id").ValueKind, Is.EqualTo(JsonValueKind.Null));

        RpcRequestDto request = _repository.Sent[0];
        Assert.That(request.Payload.GetRawText(), Does.Not.Contain("tester1").And.Not.Contain("session-1"));
        Assert.That((request.SessionId, request.RunId, request.ExpectedVersion), Is.EqualTo(("session-1", (string)null, (long?)null)));
    }

    [Test]
    public void 재도전으로_새_회차가_시작된_뒤_닫힌_결과창은_회차_밖에_남는다()
    {
        SignIn("accepted");
        double nowMs = 100;
        var screens = new RecordScreenUseCase(_events, _consent, () => nowMs);
        screens.Open("run_result");
        nowMs += 3000;
        _run = new AnalyticsRunContext("next", new PlayTimeDto { ElapsedMs = 50, ActiveMs = 20 });
        screens.Close("run_result");
        screens.Close("run_result");
        _events.Record(AnalyticsEventType.KeyboardEnhance, null, null, null);
        Flush();

        JsonElement[] sent = Events(0);
        Assert.That(sent.Select(item => item.GetProperty("event_type").GetString()),
            Is.EqualTo(new[] { "screen_open", "screen_close", "keyboard_enhance" }));
        foreach (JsonElement item in sent.Take(2))
        {
            Assert.That(item.GetProperty("run_id").ValueKind, Is.EqualTo(JsonValueKind.Null));
            Assert.That(item.GetProperty("elapsed_ms").ValueKind, Is.EqualTo(JsonValueKind.Null));
            Assert.That(item.GetProperty("active_ms").ValueKind, Is.EqualTo(JsonValueKind.Null));
        }
        Assert.That(sent[1].GetProperty("data").GetProperty("duration_ms").GetInt64(), Is.EqualTo(3000));
        Assert.That(sent[2].GetProperty("run_id").GetString(), Is.EqualTo("next"));
        Assert.That(sent[2].GetProperty("elapsed_ms").GetInt64(), Is.EqualTo(50));
        Assert.That(sent[2].GetProperty("active_ms").GetInt64(), Is.EqualTo(20));
    }

    [Test]
    public void 일시_실패한_한_건만_원래_ID와_새_요청_ID로_다시_보낸다()
    {
        SignIn("accepted");
        _repository.Statuses.Enqueue(index => index == 6 ? "retry" : "saved");
        Record(30);

        Assert.That(Sizes(), Is.EqualTo(new[] { 30, 1 }));
        Assert.That(Ids(1)[0], Is.EqualTo(Ids(0)[6]));
        Assert.That(_repository.Sent[1].RequestId, Is.Not.EqualTo(_repository.Sent[0].RequestId));
        Assert.That(_events.WaitingCount, Is.EqualTo(0));
    }

    [TestCase("duplicate")]
    [TestCase("rejected")]
    public void 중복과_확정_거절은_다시_보내지_않는다(string status)
    {
        SignIn("accepted");
        _repository.Statuses.Enqueue(index => index == 3 ? status : "saved");
        Record(30);
        Flush();
        Assert.That(Sizes(), Is.EqualTo(new[] { 30 }));
        Assert.That(_events.WaitingCount, Is.EqualTo(0));
    }

    [Test]
    public void 계속_일시_실패하면_세_번만_다시_보내고_멈춘다()
    {
        SignIn("accepted");
        for (int i = 0; i < 10; i++)
        {
            _repository.Statuses.Enqueue(index => index == 0 ? "retry" : "saved");
        }

        Record(30);
        Assert.That(Sizes(), Is.EqualTo(new[] { 30, 1, 1, 1 }));
        Assert.That(_events.WaitingCount, Is.EqualTo(1));
        Record(29);
        Assert.That(_repository.Sent.Count, Is.EqualTo(4));
    }

    [Test]
    public void 응답을_잃으면_같은_요청을_다시_보내고_새_이벤트를_섞지_않는다()
    {
        SignIn("accepted");
        _repository.IsOffline = true;
        Record(30);
        Assert.That(_repository.Sent.Count, Is.EqualTo(4));
        Record(5);
        Assert.That(_repository.Sent.Count, Is.EqualTo(4));

        _repository.IsOffline = false;
        Flush();
        Assert.That(_repository.Sent.Take(5).Distinct().Count(), Is.EqualTo(1));
        Assert.That(Sizes().Skip(4), Is.EqualTo(new[] { 30, 5 }));
        Assert.That(_events.WaitingCount, Is.EqualTo(0));
    }

    [Test]
    public void 전송할_수_없으면_가장_오래된_것부터_버리고_천_건을_유지한다()
    {
        SignIn("accepted");
        _repository.IsOffline = true;
        Record(1000);
        Assert.That(_events.WaitingCount, Is.EqualTo(1000));
        Record(1);
        Assert.That(_events.WaitingCount, Is.EqualTo(1000));

        // 결과를 모르는 첫 묶음은 바꾸지 않으므로 기다리던 31번을 버린다.
        _repository.IsOffline = false;
        _repository.Sent.Clear();
        Flush();
        long[] sent = Enumerable.Range(0, _repository.Sent.Count).SelectMany(Sequences).ToArray();
        Assert.That(sent, Is.EqualTo(Enumerable.Range(1, 1001).Where(sequence => sequence != 31)));
    }

    [Test]
    public void 보내는_중에_생긴_이벤트는_묶음을_바꾸지_않고_이어서_보낸다()
    {
        SignIn("accepted");
        UniTaskCompletionSource<bool> gate = _repository.HoldEvents();
        Record(30);
        Record(31);
        Assert.That(Sizes(), Is.EqualTo(new[] { 30 }));

        _repository.Gate = null;
        gate.TrySetResult(true);
        Assert.That(Sizes(), Is.EqualTo(new[] { 30, 30 }));
        Assert.That(_events.WaitingCount, Is.EqualTo(1));
    }

    [TestCase(RpcErrorCode.AccessDenied)]
    [TestCase(RpcErrorCode.SessionReplaced)]
    public void 서버가_참여나_세션을_인정하지_않으면_버리고_수집을_멈춘다(string errorCode)
    {
        SignIn("accepted");
        _repository.ErrorCode = errorCode;
        Record(31);
        Assert.That(_repository.Sent.Count, Is.EqualTo(1));
        Assert.That(_events.WaitingCount, Is.EqualTo(0));
        Assert.That(_consent.IsCollecting, Is.False);
    }

    [Test]
    public void 묶음_형식이_잘못되면_그_묶음만_버린다()
    {
        SignIn("accepted");
        _repository.ErrorCode = RpcErrorCode.InvalidRequest;
        Record(31);
        Assert.That(_repository.Sent.Count, Is.EqualTo(1));
        Assert.That(_events.WaitingCount, Is.EqualTo(1));
        Assert.That(_consent.IsCollecting, Is.True);
    }

    [Test]
    public void 대기_중에_철회하면_버리고_다시_참여해도_보내지_않는다()
    {
        SignIn("accepted");
        Record(29);
        Choose(false);
        Assert.That(_events.WaitingCount, Is.EqualTo(0));
        Record(30);
        Flush();
        Assert.That(_repository.Sent, Is.Empty);

        Choose(true);
        Record(1);
        Flush();
        Assert.That(Sizes(), Is.EqualTo(new[] { 1 }));
        Assert.That(Sequences(0), Is.EqualTo(new[] { 30 }));
        Assert.That(ParticipationSequence(0), Is.EqualTo(2));
    }

    [Test]
    public void 전송_중에_철회하면_늦은_응답을_쓰지_않고_다시_보내지_않는다()
    {
        SignIn("accepted");
        UniTaskCompletionSource<bool> gate = _repository.HoldEvents();
        _repository.IsOffline = true;
        Record(35);
        Choose(false);
        Assert.That(_events.WaitingCount, Is.EqualTo(0));

        _repository.Gate = null;
        gate.TrySetResult(true);
        Assert.That(_repository.Sent.Count, Is.EqualTo(1));
        Assert.That(_delays, Is.EqualTo(1));
    }

    [Test]
    public void 전송_중에_철회하고_다시_참여하면_새_이벤트만_새_순번으로_보낸다()
    {
        SignIn("accepted");
        _repository.Statuses.Enqueue(_ => "retry");
        UniTaskCompletionSource<bool> gate = _repository.HoldEvents();
        Record(30);
        Choose(false);
        Choose(true);
        Record(30);

        // 이전 묶음이 모두 일시 실패로 돌아와도 대기열에 되돌리지 않는다.
        _repository.Gate = null;
        gate.TrySetResult(true);
        Assert.That(Sizes(), Is.EqualTo(new[] { 30, 30 }));
        Assert.That(Sequences(1), Is.EqualTo(Enumerable.Range(31, 30)));
        Assert.That(ParticipationSequence(0), Is.EqualTo(0));
        Assert.That(ParticipationSequence(1), Is.EqualTo(2));
        Assert.That(_events.WaitingCount, Is.EqualTo(0));
    }

    [TestCase(false, false)]
    [TestCase(false, true)]
    [TestCase(true, false)]
    [TestCase(true, true)]
    public void 재참여_직후_재로그인하면_이전_응답과_무관하게_새_세션의_첫_행동만_한_번_보낸다(
        bool switchAccount, bool lateConsent)
    {
        SignIn("accepted");
        var batch = _repository.HoldEvents();
        _repository.Statuses.Enqueue(index => index == 0 ? "retry" : "saved");
        Record(31);
        Choose(false);
        var choice = new UniTaskCompletionSource<RpcResponseDto<AnalyticsPreferenceDto>>();
        _repository.HeldParticipation = choice;
        UniTask<bool> rejoin = _consent.ChooseAsync(true);
        Record(30);
        Flush();
        Assert.That(_events.WaitingCount, Is.Zero);
        Assert.That(Sizes(), Is.EqualTo(new[] { 30 }));

        if (!lateConsent)
        {
            choice.TrySetResult(FakeRepository.Saved("accepted"));
            Assert.That(rejoin.GetAwaiter().GetResult(), Is.True);
            Record(1);
        }

        _consent.SignOut();
        _repository.HeldParticipation = null;
        // 같은 계정은 새 로그인 응답에서 참여가 확인됐고, 다른 계정은 아직 선택 전이다.
        SignIn(switchAccount ? "pending" : "accepted", "session-2", switchAccount ? "tester2" : "tester1");
        if (lateConsent)
        {
            choice.TrySetResult(FakeRepository.Saved("accepted"));
            Assert.That(rejoin.GetAwaiter().GetResult(), Is.False);
        }

        Assert.That(_consent.IsCollecting, Is.EqualTo(!switchAccount));
        if (switchAccount)
        {
            Record(30);
            Flush();
            Assert.That(_events.WaitingCount, Is.Zero);
            Choose(true);
        }

        batch.TrySetResult(true);
        _repository.Gate = null;
        Flush();
        Assert.That(Sizes(), Is.EqualTo(new[] { 30 }));
        _events.Record(AnalyticsEventType.KeyboardEnhance, null, null, null);
        Flush();
        Flush();
        Assert.That(Sizes(), Is.EqualTo(new[] { 30, 1 }));
        Assert.That(_repository.Sent[1].SessionId, Is.EqualTo("session-2"));
        Assert.That(ParticipationSequence(1), Is.EqualTo(switchAccount ? 1 : 0));
        Assert.That(Events(1).Single().GetProperty("event_type").GetString(), Is.EqualTo("keyboard_enhance"));
        Assert.That(Ids(0), Does.Not.Contain(Ids(1).Single()));
        Assert.That(_events.WaitingCount, Is.Zero);
    }

    [TestCase(true)]
    [TestCase(false)]
    public void 계정이_바뀌면_이전_계정의_이벤트를_보내지_않는다(bool signsOut)
    {
        SignIn("accepted");
        _repository.IsOffline = true;
        Record(35);
        if (signsOut)
        {
            _consent.SignOut();
        }

        _repository.IsOffline = false;
        _repository.Sent.Clear();
        SignIn("accepted", "session-2", "tester2");
        Assert.That(_events.WaitingCount, Is.EqualTo(0));
        Record(1);
        Flush();
        Assert.That(Sizes(), Is.EqualTo(new[] { 1 }));
        Assert.That(Sequences(0), Is.EqualTo(new[] { 36 }));
        Assert.That(_repository.Sent[0].SessionId, Is.EqualTo("session-2"));
    }

    // 서버의 허용 목록과 어긋나면 이벤트가 조용히 버려지므로 SQL과 직접 비교한다.
    [Test]
    public void 이벤트_종류와_상세_필드가_서버의_허용_목록과_같다()
    {
        string sql = File.ReadAllText(MigrationPath);
        string rules = Regex.Match(sql, @"from \(values(.*?)\) r \(event_type, rule\)", RegexOptions.Singleline).Groups[1].Value;
        IEnumerable<string> serverTypes = Regex.Matches(rules, @"\('(\w+)',").Cast<Match>().Select(match => match.Groups[1].Value);
        IEnumerable<string> clientTypes = typeof(AnalyticsEventType).GetFields().Select(field => (string)field.GetRawConstantValue());
        Assert.That(clientTypes, Is.EquivalentTo(serverTypes));

        IEnumerable<string> serverFields = Regex.Matches(rules, @"""(\w+)"":""(?:ms|int|code|bool|time)!?""")
            .Cast<Match>().Select(match => match.Groups[1].Value).Distinct();
        IEnumerable<string> clientFields = typeof(AnalyticsEventDataDto).GetProperties()
            .Select(property => property.GetCustomAttribute<System.Text.Json.Serialization.JsonPropertyNameAttribute>().Name);
        Assert.That(clientFields, Is.EquivalentTo(serverFields));
    }

    private void SignIn(string status, string sessionId = "session-1", string loginId = "tester1")
    {
        _player = new PlayerStateDto
        {
            SessionId = sessionId,
            Profile = new ProfileDto { LoginId = loginId },
            Analytics = new AnalyticsPreferenceDto { ParticipationStatus = status, NoticeVersion = AnalyticsPreference.NoticeVersion }
        };
        _consent.SignIn();
    }

    private void Record(int count)
    {
        for (int i = 0; i < count; i++)
        {
            _events.Record(AnalyticsEventType.InventoryOpen, null, null, null);
        }
    }

    private void Flush()
    {
        _events.FlushAsync().GetAwaiter().GetResult();
    }

    private void Choose(bool isAccepted)
    {
        Assert.That(_consent.ChooseAsync(isAccepted).GetAwaiter().GetResult(), Is.True);
    }

    private int ParticipationSequence(int index)
    {
        return _repository.Sent[index].Payload.GetProperty("participation_sequence").GetInt32();
    }

    private JsonElement[] Events(int index)
    {
        return _repository.Sent[index].Payload.GetProperty("events").EnumerateArray().ToArray();
    }

    private IEnumerable<int> Sizes()
    {
        return _repository.Sent.Select((_, index) => Events(index).Length);
    }

    private string[] Ids(int index)
    {
        return Events(index).Select(sent => sent.GetProperty("event_id").GetString()).ToArray();
    }

    private long[] Sequences(int index)
    {
        return Events(index).Select(sent => sent.GetProperty("event_sequence").GetInt64()).ToArray();
    }

    private class FakeRepository : AnalyticsRepository
    {
        public FakeRepository() : base(null, null)
        {
        }

        public List<RpcRequestDto> Sent { get; } = new();
        public Queue<Func<int, string>> Statuses { get; } = new();
        public UniTaskCompletionSource<RpcResponseDto<AnalyticsPreferenceDto>> HeldParticipation { get; set; }
        public UniTaskCompletionSource<bool> Gate { get; set; }
        public bool IsOffline { get; set; }
        public string ErrorCode { get; set; }

        public static RpcResponseDto<AnalyticsPreferenceDto> Saved(string status)
        {
            return new RpcResponseDto<AnalyticsPreferenceDto>
            {
                Success = true,
                Result = new AnalyticsPreferenceDto { ParticipationStatus = status, NoticeVersion = AnalyticsPreference.NoticeVersion }
            };
        }

        public UniTaskCompletionSource<bool> HoldEvents()
        {
            Gate = new UniTaskCompletionSource<bool>();
            return Gate;
        }

        public override UniTask<RpcResponseDto<AnalyticsPreferenceDto>> SaveParticipationAsync(RpcRequestDto request, Func<bool> canSend)
        {
            return HeldParticipation?.Task ?? UniTask.FromResult(Saved(request.Payload.GetProperty("status").GetString()));
        }

        public override async UniTask<RpcResponseDto<AnalyticsReceiptDto>> SubmitEventsAsync(RpcRequestDto request, Func<bool> canSend)
        {
            Sent.Add(request);
            if (Gate != null)
            {
                await Gate.Task;
            }

            if (IsOffline)
            {
                throw new RequestFailedException(RequestFailure.Transient, null);
            }

            Func<int, string> getStatus = Statuses.Count > 0 ? Statuses.Dequeue() : _ => "saved";
            return new RpcResponseDto<AnalyticsReceiptDto>
            {
                Success = ErrorCode == null,
                ErrorCode = ErrorCode,
                Result = new AnalyticsReceiptDto
                {
                    Events = request.Payload.GetProperty("events").EnumerateArray().Select((sent, index) => new AnalyticsEventReceiptDto
                    {
                        EventId = sent.GetProperty("event_id").GetString(),
                        Status = getStatus(index)
                    }).ToList()
                }
            };
        }
    }
}
