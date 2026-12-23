using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public class AnalyticsInputTests
{
    private double _nowMs;
    private PlayerStateDto _player;
    private RequestStatusManager _status;
    private RunManager _runManager;
    private EnhanceManager _enhanceManager;
    private FakeEnhanceRepository _enhanceRepository;
    private FakeAnalyticsRepository _analyticsRepository;
    private AnalyticsConsentManager _consent;
    private AnalyticsEventManager _events;
    private RecordEnhanceInputUseCase _enhanceInput;
    private RecordFinalChargeUseCase _finalCharge;
    private RecordShortcutUseCase _shortcut;
    private RecordScreenUseCase _screen;
    private FlushAnalyticsUseCase _flush;

    [SetUp]
    public void SetUp()
    {
        _nowMs = 0;
        MasterDataManager masterData = EquipmentTestData.CreateMasterData();
        _status = new RequestStatusManager();
        var buffs = new BuffManager(_status, new BuffTimer(() => _nowMs));
        var equipments = new EquipmentManager(masterData);
        var currency = new CurrencyManager(masterData);
        var relics = new RelicManager(masterData, null, _status);
        var synergy = new SynergyManager(masterData, relics);
        var shop = new ShopManager(null, masterData, _status, currency, relics, synergy, buffs);
        var runState = new RunStateManager(currency, equipments, relics, synergy, buffs, shop);
        var sell = new SellManager(null, masterData, _status, currency, equipments, relics, buffs, shop, runState);
        var requests = new GameRequestManager(null, null, null, new RunVersion());
        _enhanceRepository = new FakeEnhanceRepository();
        _enhanceManager = new EnhanceManager(
            _enhanceRepository, masterData, requests, _status, currency, equipments, buffs, sell, runState, () => _nowMs);
        _runManager = new RunManager(
            new FakeRunRepository(masterData.Rules.VersionId), new RunVersion(), masterData, requests, _status, buffs,
            _enhanceManager, runState);

        _analyticsRepository = new FakeAnalyticsRepository();
        var analyticsRequests = new AnalyticsRequestManager(_ => UniTask.CompletedTask);
        _consent = new AnalyticsConsentManager(_analyticsRepository, analyticsRequests, () => _player);
        _events = new AnalyticsEventManager(
            _analyticsRepository, analyticsRequests, _consent, () => null, () => new DateTime(2026, 12, 23, 0, 0, 0, DateTimeKind.Utc));
        _enhanceInput = new RecordEnhanceInputUseCase(_events, _runManager, _enhanceManager, () => _nowMs);
        _finalCharge = new RecordFinalChargeUseCase(_events, _enhanceManager, () => _nowMs);
        _shortcut = new RecordShortcutUseCase(_events, _runManager, _status, sell);
        _screen = new RecordScreenUseCase(_events, _consent, () => _nowMs);
        _flush = new FlushAnalyticsUseCase(_events);
        SignIn("accepted");
        _runManager.StartAsync().GetAwaiter().GetResult();
        SetPreview(true);
    }

    [Test]
    public void 강화_입력의_수단과_직전_입력과의_간격을_남긴다()
    {
        _enhanceInput.Execute(false);
        _nowMs = 180;
        _enhanceInput.Execute(true);
        Assert.That(Flush(), Is.EqualTo(new[] { "mouse_enhance {}", @"keyboard_enhance {""interval_ms"":180}" }));
    }

    [Test]
    public void 막힌_입력도_수단을_남기고_이유를_따로_남긴다()
    {
        SetPreview(false);
        _enhanceInput.Execute(false);
        SetPreview(true);
        using (_status.LockInput())
        {
            _enhanceInput.Execute(false);
        }

        _enhanceManager.EnhanceAsync(new PlayTimeDto(), _ => UniTask.CompletedTask, _ => UniTask.CompletedTask).Forget();
        _enhanceInput.Execute(false);

        string[] sent = Flush();
        Assert.That(sent.Count(text => text.StartsWith("mouse_enhance")), Is.EqualTo(3));
        Assert.That(sent.Where(text => text.StartsWith("enhance_blocked")), Is.EqualTo(new[]
        {
            @"enhance_blocked {""reason"":""insufficient_gold""}", @"enhance_blocked {""reason"":""unavailable""}",
            @"enhance_blocked {""reason"":""requesting""}"
        }));
    }

    [Test]
    public void 회차_밖의_입력은_남기지_않고_다시_들어오면_간격을_새로_센다()
    {
        _enhanceInput.Execute(false);
        _runManager.Leave();
        _enhanceInput.Execute(false);
        _shortcut.Execute("sell");
        _nowMs = 5000;
        _runManager.ResumeAsync().GetAwaiter().GetResult();
        SetPreview(true);
        _enhanceInput.Execute(false);
        Assert.That(Flush(), Is.EqualTo(new[] { "mouse_enhance {}", "mouse_enhance {}" }));
    }

    [Test]
    public void 홀드를_그만두면_취소를_한_번만_남긴다()
    {
        _finalCharge.Start();
        _nowMs = 700;
        _finalCharge.Cancel();
        _finalCharge.Cancel();
        Assert.That(Flush(), Is.EqualTo(new[] { "final_charge_start {}", @"final_charge_cancel {""duration_ms"":700}" }));
    }

    [TestCase(true)]
    [TestCase(false)]
    public void 끝까지_누른_홀드는_취소로_남기지_않는다(bool isCompletedFirst)
    {
        _finalCharge.Start();
        if (isCompletedFirst)
        {
            _finalCharge.Complete();
        }
        else
        {
            // 강화를 요청하면서 버튼이 먼저 사라진 경우
            _enhanceManager.EnhanceAsync(new PlayTimeDto(), _ => UniTask.CompletedTask, _ => UniTask.CompletedTask).Forget();
        }

        _finalCharge.Cancel();
        Assert.That(Flush(), Is.EqualTo(new[] { "final_charge_start {}" }));
    }

    [Test]
    public void 단축키를_쓴_것과_막힌_것을_나눈다()
    {
        _shortcut.Execute("sell");
        using (_status.LockInput())
        {
            _shortcut.Execute("relic");
        }

        _status.Begin();
        _shortcut.Execute("sell");
        _status.End();
        Assert.That(Flush(), Is.EqualTo(new[]
        {
            "shortcut_used:sell {}", @"input_blocked:relic {""reason"":""unavailable""}",
            @"input_blocked:sell {""reason"":""requesting""}"
        }));
    }

    [Test]
    public void 창이_열려_있던_시간을_남기고_참여하기_전에_연_창은_남기지_않는다()
    {
        _screen.Open("relic_manage");
        _nowMs = 1200;
        _screen.Close("relic_manage");
        Assert.That(Flush(), Is.EqualTo(new[] { "screen_open:relic_manage {}", @"screen_close:relic_manage {""duration_ms"":1200}" }));

        _analyticsRepository.Sent.Clear();
        SignIn("declined");
        _screen.Open("relic_manage");
        SignIn("accepted");
        _screen.Close("relic_manage");
        Assert.That(Flush(), Is.Empty);
    }

    [Test]
    public void 탭을_떠나면_한_번만_남기고_바로_보내며_돌아오면_떠난_시간을_남긴다()
    {
        _flush.SetAway(true, 1000);
        _flush.SetAway(true, 1100);
        Assert.That(_events.WaitingCount, Is.EqualTo(0));
        _flush.SetAway(false, 4000);
        _flush.SetAway(false, 4100);
        _flush.ReturnToTitle();
        Assert.That(Flush(), Is.EqualTo(new[] { "browser_inactive {}", @"browser_active {""duration_ms"":3000}", "return_title {}" }));
    }

    [TestCase("pending")]
    [TestCase("declined")]
    public void 참여하지_않으면_입력과_화면을_남기지_않는다(string status)
    {
        SignIn(status);
        _enhanceInput.Execute(false);
        _shortcut.Execute("sell");
        _finalCharge.Start();
        _finalCharge.Cancel();
        _screen.Open("relic_manage");
        _flush.SetAway(true, 0);
        _flush.SetAway(false, 1);
        _flush.ReturnToTitle();
        Assert.That(Flush(), Is.Empty);
    }

    [Test]
    public void 프리팹의_입력_참조가_강화와_판매와_유물_액션이다()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/02_Prefab/Analytics/AnalyticsConsent.prefab");
        Assert.That(prefab.GetComponent<AnalyticsScreenBinder>(), Is.Not.Null);
        var binder = new SerializedObject(prefab.GetComponent<AnalyticsInputBinder>());
        // 테스트 어셈블리는 Input System을 참조하지 않으므로 에셋 이름으로 확인한다.
        Assert.That(new[] { "_enhanceAction", "_sellAction", "_relicAction" }.Select(field => binder.FindProperty(field).objectReferenceValue.name),
            Is.EqualTo(new[] { "Player/Enhance", "Player/Sell", "Player/OpenRelic" }));
    }

    private void SignIn(string status)
    {
        _player = new PlayerStateDto
        {
            SessionId = "session",
            Profile = new ProfileDto { LoginId = "tester" },
            Analytics = new AnalyticsPreferenceDto { ParticipationStatus = status, NoticeVersion = AnalyticsPreference.NoticeVersion }
        };
        _consent.SignIn();
    }

    private void SetPreview(bool isAffordable)
    {
        string affordable = isAffordable ? "true" : "false";
        _enhanceManager.ApplyStateChanges(Parse($@"{{""enhance"":{{""combo"":0,""preview"":{{""cost"":10,""is_affordable"":{affordable}}}}}}}"));
    }

    // "종류:콘텐츠 상세" 형식으로 보낸 이벤트를 모두 돌려준다.
    private string[] Flush()
    {
        _flush.Execute();
        return _analyticsRepository.Sent.SelectMany(request => request.Payload.GetProperty("events").EnumerateArray()).Select(sent =>
        {
            string content = sent.GetProperty("content_id").GetString();
            string suffix = content == null ? string.Empty : $":{content}";
            JsonElement data = sent.GetProperty("data");
            return $"{sent.GetProperty("event_type").GetString()}{suffix} {(data.ValueKind == JsonValueKind.Null ? "{}" : data.GetRawText())}";
        }).ToArray();
    }

    private static JsonElement Parse(string json)
    {
        return JsonDocument.Parse(json).RootElement;
    }

    private class FakeEnhanceRepository : EnhanceRepository
    {
        public FakeEnhanceRepository() : base(null)
        {
        }

        // 응답하지 않아 요청 중으로 남는다.
        public override UniTask<RpcResponseDto<EnhanceResultDto>> EnhanceAsync(
            Guid equipmentId, BuffTimerSampleDto buffTimer, PlayTimeDto playTime)
        {
            return new UniTaskCompletionSource<RpcResponseDto<EnhanceResultDto>>().Task;
        }
    }

    private class FakeRunRepository : RunRepository
    {
        private readonly string _balanceVersionId;

        public FakeRunRepository(string balanceVersionId) : base(null)
        {
            _balanceVersionId = balanceVersionId;
        }

        public override UniTask<RpcResponseDto<RunEntryDto>> StartAsync(string executionId, RunVersion replaced)
        {
            return Respond();
        }

        public override UniTask<RpcResponseDto<RunEntryDto>> LoadAsync(string mode, string executionId)
        {
            return Respond();
        }

        private UniTask<RpcResponseDto<RunEntryDto>> Respond()
        {
            return UniTask.FromResult(new RpcResponseDto<RunEntryDto>
            {
                Success = true,
                SaveVersion = 1,
                Result = new RunEntryDto
                {
                    Run = new RunSummaryDto { RunId = "run", Status = "in_progress", BalanceVersionId = _balanceVersionId }
                },
                StateChanges = Parse($@"{{""storage"":[null,null,null,null,null],
                    ""active_equipment"":{{""instance_id"":""{Guid.NewGuid()}"",""current_level"":3}},
                    ""buffs"":[],""run"":{{""forge_stage"":3}}}}")
            });
        }
    }

    private class FakeAnalyticsRepository : AnalyticsRepository
    {
        public FakeAnalyticsRepository() : base(null, null)
        {
        }

        public List<RpcRequestDto> Sent { get; } = new();

        public override UniTask<RpcResponseDto<AnalyticsReceiptDto>> SubmitEventsAsync(RpcRequestDto request)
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
