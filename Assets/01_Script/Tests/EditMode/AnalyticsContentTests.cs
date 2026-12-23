using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

// ANA-15: 상점, 보관함, 도감의 체류와 사지 않고 닫은 것
public class AnalyticsContentTests
{
    private const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic;

    private double _nowMs;
    private PlayerStateDto _player;
    private RequestStatusManager _status;
    private RunManager _runManager;
    private ShopManager _shop;
    private CodexManager _codex;
    private CurrencyManager _currency;
    private FakeAnalyticsRepository _analyticsRepository;
    private AnalyticsConsentManager _consent;
    private FlushAnalyticsUseCase _flush;
    private RecordScreenUseCase _screen;
    private RecordContentUseCase _content;

    [SetUp]
    public void SetUp()
    {
        _nowMs = 0;
        MasterDataManager masterData = CreateMasterData();
        _status = new RequestStatusManager();
        var buffs = new BuffManager(_status, new BuffTimer(() => _nowMs));
        var equipment = new EquipmentManager(masterData);
        _currency = new CurrencyManager(masterData);
        var relics = new RelicManager(masterData, null, _status);
        var synergy = new SynergyManager(masterData, relics);
        _codex = new CodexManager(masterData, null, buffs, _status, null, relics);
        _shop = new ShopManager(null, masterData, _status, _currency, relics, synergy, buffs, _codex);
        var runState = new RunStateManager(_currency, equipment, relics, synergy, buffs, _shop);
        var sell = new SellManager(null, masterData, _status, _currency, equipment, relics, buffs, _shop, runState);
        var requests = new GameRequestManager(null, null, null, new RunVersion());
        var enhance = new EnhanceManager(
            null, masterData, requests, _status, _currency, equipment, buffs, sell, runState, () => _nowMs);
        _runManager = new RunManager(
            new FakeRunRepository(masterData.Rules.VersionId), new RunVersion(), masterData, requests, _status, buffs,
            enhance, runState);

        _analyticsRepository = new FakeAnalyticsRepository();
        var analyticsRequests = new AnalyticsRequestManager(_ => UniTask.CompletedTask);
        _consent = new AnalyticsConsentManager(_analyticsRepository, analyticsRequests, () => _player);
        var events = new AnalyticsEventManager(
            _analyticsRepository, analyticsRequests, _consent, () => null, () => new DateTime(2026, 12, 23, 0, 0, 0, DateTimeKind.Utc));
        _flush = new FlushAnalyticsUseCase(events);
        _screen = new RecordScreenUseCase(events, _consent, () => _nowMs);
        _content = new RecordContentUseCase(events, _consent, _runManager, _shop, _currency, _codex, () => _nowMs);
        SignIn("accepted");
        _runManager.ResumeAsync().GetAwaiter().GetResult();
        _codex.Resume(new CodexStateDto { Entries = new CodexEntryDto[0], Growth = new CodexGrowthDto { Target = 55 } });
        SetEther(4);
        _shop.Restore(Shop(1, 2));
    }

    [Test]
    public void 사지_않고_닫으면_체류와_함께_따로_남긴다()
    {
        _content.Update(false);
        _shop.SetOpen(true);
        _content.Update(false);
        _nowMs = 1500;
        _content.Update(false);
        _shop.SetOpen(false);
        _content.Update(false);
        _content.Update(false);
        Assert.That(Flush(), Is.EqualTo(new[]
        {
            @"shop_open {""ether"":4}", @"shop_close {""duration_ms"":1500,""ether"":4}",
            @"shop_exit_without_purchase {""duration_ms"":1500}"
        }));
    }

    [Test]
    public void 머무는_동안_샀으면_갱신한_뒤에도_미구매로_남기지_않는다()
    {
        _shop.SetOpen(true);
        _content.Update(false);
        _shop.Restore(Shop(1, 3));
        SetEther(3);
        _shop.Restore(Shop(2, 3));
        _nowMs = 900;
        _shop.SetOpen(false);
        _content.Update(false);
        Assert.That(Flush(), Is.EqualTo(new[] { @"shop_open {""ether"":4}", @"shop_close {""duration_ms"":900,""ether"":3}" }));

        // 다음 방문은 앞의 구매와 따로 센다.
        _analyticsRepository.Sent.Clear();
        _shop.SetOpen(true);
        _content.Update(false);
        _shop.SetOpen(false);
        _content.Update(false);
        Assert.That(Flush().Last(), Does.StartWith("shop_exit_without_purchase"));
    }

    [Test]
    public void 교체_확인_취소는_방문을_유지하고_같은_프레임의_상점_재진입은_나눈다()
    {
        Assert.That(_shop.SetOpen(true), Is.True);
        _content.Update(false);
        _nowMs = 100;
        bool approved = _shop.ApproveAsync(1, () => UniTask.FromResult<bool?>(true),
            () => UniTask.FromResult(false)).GetAwaiter().GetResult();
        Assert.That(approved, Is.False);
        _nowMs = 500;
        Assert.That(_shop.SetOpen(false), Is.True);
        Assert.That(_shop.SetOpen(true), Is.True);
        _content.Update(false);
        _shop.Restore(Shop(2, 3));
        _nowMs = 800;
        _shop.SetOpen(false);
        _content.Update(false);

        Assert.That(Flush(), Is.EqualTo(new[]
        {
            @"shop_open {""ether"":4}", @"shop_close {""duration_ms"":500,""ether"":4}",
            @"shop_exit_without_purchase {""duration_ms"":500}",
            @"shop_open {""ether"":4}", @"shop_close {""duration_ms"":300,""ether"":4}"
        }));
    }

    [Test]
    public void 확인과_요청으로_입력이_막힌_동안에도_한_번_머문_것으로_센다()
    {
        _shop.SetOpen(true);
        _content.Update(false);
        var check = new UniTaskCompletionSource<bool?>();
        UniTask<bool> approving = _shop.ApproveAsync(1, () => check.Task, null);
        Assert.That(_shop.State, Is.EqualTo(ShopState.Requesting));
        _content.Update(false);
        check.TrySetResult(false);
        approving.GetAwaiter().GetResult();
        _content.Update(false);
        Assert.That(Flush(), Is.EqualTo(new[] { @"shop_open {""ether"":4}" }));
    }

    [Test]
    public void 회차가_끊겨_닫히면_머문_시간만_남긴다()
    {
        _runManager.Left += _flush.ReturnToTitle;
        _shop.SetOpen(true);
        _content.Update(true);
        _nowMs = 100;
        _screen.Open("target_level");
        _nowMs = 700;
        _runManager.Leave();
        _runManager.Leave();
        Assert.That(_analyticsRepository.Sent.Count, Is.EqualTo(1));
        _nowMs = 900;
        _content.Update(true);
        _screen.Close("target_level");
        string[] events = Flush();
        Assert.That(_analyticsRepository.Sent.Count, Is.EqualTo(1));
        Assert.That(events, Is.EqualTo(new[]
        {
            @"shop_open {""ether"":4}", "inventory_open {}", "screen_open {}", @"screen_close {""duration_ms"":600}",
            @"shop_close {""duration_ms"":700,""ether"":4}", @"inventory_close {""duration_ms"":700}", "return_title {}"
        }));
    }

    [Test]
    public void 도감을_닫고_같은_프레임에_다시_열면_체류를_나눠_센다()
    {
        Assert.That(_codex.Open(), Is.True);
        _content.Update(false);
        _nowMs = 2500;
        _codex.Close();
        Assert.That(_codex.Open(), Is.True);
        _content.Update(false);
        _nowMs += 300;
        _codex.Close();
        _content.Update(false);
        Assert.That(Flush(), Is.EqualTo(new[]
        {
            "codex_open {}", @"codex_close {""duration_ms"":2500}",
            "codex_open {}", @"codex_close {""duration_ms"":300}"
        }));
    }

    [Test]
    public void 유물_관리를_닫고_같은_프레임에_다시_열면_체류를_나눠_센다()
    {
        var root = new GameObject();
        root.SetActive(false);
        try
        {
            var bar = root.AddComponent<RelicBarView>();
            var binder = root.AddComponent<AnalyticsScreenBinder>();
            var popup = new GameObject();
            popup.transform.SetParent(root.transform);
            popup.SetActive(false);
            typeof(RelicBarView).GetField("_popup", Fields).SetValue(bar, popup);
            binder.Initialize(_screen, bar, root.AddComponent<SellConfirmPopup>(),
                root.AddComponent<ProbabilityDetailPopup>(), root.AddComponent<TargetLevelPanel>());
            var changed = (Action<bool>)typeof(RelicBarView).GetField("PopupChanged", Fields).GetValue(bar);
            popup.SetActive(true);
            changed?.Invoke(true);
            Update(binder);
            _nowMs = 800;
            popup.SetActive(false);
            changed?.Invoke(false);
            popup.SetActive(true);
            changed?.Invoke(true);
            Update(binder);
            _nowMs = 1100;
            popup.SetActive(false);
            changed?.Invoke(false);
            Update(binder);
            Assert.That(Flush(), Is.EqualTo(new[]
            {
                "screen_open {}", @"screen_close {""duration_ms"":800}",
                "screen_open {}", @"screen_close {""duration_ms"":300}"
            }));
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    [Test]
    public void 보관함_재진입과_판매_취소_뒤_다시_연_확인창을_프레임_사이에도_구분한다()
    {
        var root = new GameObject();
        root.SetActive(false);
        try
        {
            var bar = root.AddComponent<StorageSlotBarView>();
            var binder = root.AddComponent<AnalyticsScreenBinder>();
            binder.Initialize(_screen, root.AddComponent<RelicBarView>(), root.AddComponent<SellConfirmPopup>(),
                root.AddComponent<ProbabilityDetailPopup>(), root.AddComponent<TargetLevelPanel>());
            binder.AddContent(_content, bar);
            var opened = (Action)typeof(StorageSlotBarView).GetField("Opened", Fields).GetValue(bar);
            var recorder = root.GetComponent<AnalyticsSaleRecorder>();
            void ShowSale(bool show) =>
                typeof(AnalyticsSaleRecorder).GetMethod(show ? "OnEnable" : "OnDisable", Fields).Invoke(recorder, null);

            using var pause = new Pause();
            SetField(bar, "_pause", pause);
            opened();
            _nowMs = 100;
            ShowSale(true);
            _nowMs = 300;
            ShowSale(false);
            ShowSale(true);
            _nowMs = 800;
            ShowSale(false);
            SetField(bar, "_pause", null);
            SetField(bar, "_pause", pause);
            opened();
            _nowMs = 850;
            SetField(bar, "_pause", null);
            Update(binder);

            Assert.That(Flush(), Is.EqualTo(new[]
            {
                "inventory_open {}", "screen_open {}", @"screen_close {""duration_ms"":200}",
                "screen_open {}", @"screen_close {""duration_ms"":500}", @"inventory_close {""duration_ms"":800}",
                "inventory_open {}", @"inventory_close {""duration_ms"":50}"
            }));
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    // 드래그와 바로 보관도 조작을 막지만 보관함을 연 것은 아니다.
    [Test]
    public void 보관함은_관리_화면을_연_동안만_센다()
    {
        var root = new GameObject();
        root.SetActive(false);
        try
        {
            var bar = root.AddComponent<StorageSlotBarView>();
            var binder = root.AddComponent<AnalyticsScreenBinder>();
            binder.AddContent(_content, bar);
            using var pause = new Pause();
            SetField(bar, "_dragPause", pause);
            Update(binder);
            SetField(bar, "_dragPause", null);
            Update(binder);
            Assert.That(Flush(), Is.Empty);

            SetField(bar, "_pause", pause);
            ((Action)typeof(StorageSlotBarView).GetField("Opened", Fields).GetValue(bar)).Invoke();
            Update(binder);
            _nowMs = 3000;
            Update(binder);
            SetField(bar, "_pause", null);
            Update(binder);
            Assert.That(Flush(), Is.EqualTo(new[] { "inventory_open {}", @"inventory_close {""duration_ms"":3000}" }));
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    [Test]
    public void 보관함_상세에서_확인을_취소하고_재승인해도_이어하기까지_방문은_한_번이다()
    {
        var root = new GameObject();
        root.SetActive(false);
        try
        {
            var bar = root.AddComponent<StorageSlotBarView>();
            var binder = root.AddComponent<AnalyticsScreenBinder>();
            binder.AddContent(_content, bar);
            _runManager.Left += _flush.ReturnToTitle;
            using var pause = new Pause();
            SetField(bar, "_pause", pause);
            ((Action)typeof(StorageSlotBarView).GetField("Opened", Fields).GetValue(bar)).Invoke();
            Update(binder);

            // 확인 취소로 요청 잠금만 풀리고 상세의 선택과 메뉴는 유지된다.
            _nowMs = 100;
            SetField(bar, "_busy", true);
            Update(binder);
            _nowMs = 300;
            SetField(bar, "_busy", false);
            Update(binder);
            Assert.That(Flush(), Is.EqualTo(new[] { "inventory_open {}" }));

            // 재승인 후 장비 스냅샷이 바뀌면 메뉴가 먼저 닫히고 연출이 끝나야 잠금이 풀린다.
            _nowMs = 500;
            SetField(bar, "_busy", true);
            Update(binder);
            _nowMs = 800;
            SetField(bar, "_pause", null);
            Update(binder);
            _nowMs = 1100;
            SetField(bar, "_busy", false);
            Update(binder);
            _runManager.Leave();
            _runManager.ResumeAsync().GetAwaiter().GetResult();
            _nowMs = 2100;
            Update(binder);
            Assert.That(Flush(), Is.EqualTo(new[]
            {
                "inventory_open {}", @"inventory_close {""duration_ms"":1100}", "return_title {}"
            }));
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    [Test]
    public void 보관함_화면이_없어도_상점을_남긴다()
    {
        var root = new GameObject();
        try
        {
            var binder = root.AddComponent<AnalyticsScreenBinder>();
            binder.AddContent(_content, null);
            _shop.SetOpen(true);
            Update(binder);
            Assert.That(Flush(), Is.EqualTo(new[] { @"shop_open {""ether"":4}" }));
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    [Test]
    public void 고른_도감_카드를_고를_때마다_남기고_화면을_없애면_멈춘다()
    {
        var root = new GameObject();
        root.SetActive(false);
        try
        {
            var codexView = root.AddComponent<CodexView>();
            var binder = root.AddComponent<AnalyticsScreenBinder>();
            binder.AddContent(_content, null, codexView);
            var select = (Action<string>)typeof(CodexView).GetField("ContentSelected", Fields).GetValue(codexView);
            select("R20");
            select("EQ-001");
            select("R20");
            typeof(AnalyticsScreenBinder).GetMethod("OnDestroy", Fields).Invoke(binder, null);
            Assert.That(typeof(CodexView).GetField("ContentSelected", Fields).GetValue(codexView), Is.Null);

            _flush.Execute();
            Assert.That(_analyticsRepository.Sent.Single().Payload.GetProperty("events").EnumerateArray().Select(
                sent => $"{sent.GetProperty("event_type").GetString()}:{sent.GetProperty("content_id").GetString()}"),
                Is.EqualTo(new[] { "codex_content_viewed:R20", "codex_content_viewed:EQ-001", "codex_content_viewed:R20" }));

            SignIn("declined");
            _analyticsRepository.Sent.Clear();
            select("R20");
            Assert.That(Flush(), Is.Empty);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    [TestCase("pending")]
    [TestCase("declined")]
    public void 참여하지_않으면_남기지_않고_열어_둔_채_참여해도_닫을_때_남기지_않는다(string status)
    {
        SignIn(status);
        _shop.SetOpen(true);
        _codex.Open();
        _content.Update(true);
        SignIn("accepted");
        _content.Update(true);
        _shop.SetOpen(false);
        _codex.Close();
        _content.Update(false);
        Assert.That(Flush(), Is.Empty);
    }

    [Test]
    public void 열어_둔_동안_철회했다가_다시_참여해도_앞의_체류를_남기지_않는다()
    {
        _content.Update(true);
        SignIn("declined");
        SignIn("accepted");
        _nowMs = 5000;
        _content.Update(false);
        Assert.That(Flush(), Is.Empty);
    }

    [Test]
    public void 철회_중에_열고_첫_프레임_전에_재참여한_화면은_다시_열어야_센다()
    {
        var root = new GameObject();
        var detail = new GameObject();
        root.SetActive(false);
        detail.SetActive(false);
        try
        {
            var binder = root.AddComponent<AnalyticsScreenBinder>();
            binder.Initialize(_screen, root.AddComponent<RelicBarView>(), root.AddComponent<SellConfirmPopup>(),
                detail.AddComponent<ProbabilityDetailPopup>(), root.AddComponent<TargetLevelPanel>());
            binder.AddContent(_content, null);
            Assert.That(_consent.ChooseAsync(false).GetAwaiter().GetResult(), Is.True);
            detail.SetActive(true);
            Assert.That(_shop.SetOpen(true), Is.True);
            Assert.That(_consent.ChooseAsync(true).GetAwaiter().GetResult(), Is.True);
            Update(binder);
            _nowMs = 5000;
            detail.SetActive(false);
            _shop.SetOpen(false);
            Update(binder);
            Assert.That(Flush(), Is.Empty);

            detail.SetActive(true);
            Update(binder);
            _nowMs += 200;
            detail.SetActive(false);
            Update(binder);
            Assert.That(Flush(), Is.EqualTo(new[] { "screen_open {}", @"screen_close {""duration_ms"":200}" }));
        }
        finally
        {
            Object.DestroyImmediate(root);
            Object.DestroyImmediate(detail);
        }
    }

    private static void Update(AnalyticsScreenBinder binder)
    {
        typeof(AnalyticsScreenBinder).GetMethod("Update", Fields).Invoke(binder, null);
    }

    private static void SetField(StorageSlotBarView bar, string name, object value)
    {
        typeof(StorageSlotBarView).GetField(name, Fields).SetValue(bar, value);
    }

    private void SetEther(int ether)
    {
        _currency.ApplySnapshot(new CurrencySnapshotDto
        {
            Ether = ether,
            RunStats = new CurrencyRunStatsDto(),
            LifetimeStats = new CurrencyLifetimeStatsDto()
        });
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

    private string[] Flush()
    {
        _flush.Execute();
        return _analyticsRepository.Sent.SelectMany(request => request.Payload.GetProperty("events").EnumerateArray()).Select(sent =>
        {
            JsonElement data = sent.GetProperty("data");
            return $"{sent.GetProperty("event_type").GetString()} {(data.ValueKind == JsonValueKind.Null ? "{}" : data.GetRawText())}";
        }).ToArray();
    }

    private static ShopStateDto Shop(long version, long purchaseCount)
    {
        return new ShopStateDto
        {
            ShopVersion = version,
            PurchaseCount = purchaseCount,
            Slots = Enumerable.Range(0, 3).Select(i => new ShopSlotDto { SlotIndex = i, RelicId = $"R0{i + 1}" }).ToArray()
        };
    }

    private static MasterDataManager CreateMasterData()
    {
        MasterDataManager masterData = EquipmentTestData.CreateMasterData();
        string[] keys = { EquipmentConfigDto.ContentId, EquipmentDefinitionDto.ContentId, EquipmentGradeDto.ContentId };
        List<BalanceRuleDto> rules = keys.SelectMany(key => masterData.Rules.GetAll("equipment", key)).ToList();
        rules.Add(new BalanceRuleDto
        {
            SystemType = "shop",
            ContentId = "shop_config",
            RuleData = JsonSerializer.SerializeToElement(new { slot_count = 3, max_locked_count = 1 })
        });
        typeof(MasterDataManager).GetProperty(nameof(MasterDataManager.Rules))
            .SetValue(masterData, new BalanceRuleSet(masterData.Rules.VersionId, rules));
        return masterData;
    }

    private class Pause : IDisposable
    {
        public void Dispose()
        {
        }
    }

    private class FakeRunRepository : RunRepository
    {
        private readonly string _balanceVersionId;

        public FakeRunRepository(string balanceVersionId) : base(null)
        {
            _balanceVersionId = balanceVersionId;
        }

        public override UniTask<RpcResponseDto<RunEntryDto>> LoadAsync(string mode, string executionId)
        {
            return UniTask.FromResult(new RpcResponseDto<RunEntryDto>
            {
                Success = true,
                SaveVersion = 1,
                Result = new RunEntryDto
                {
                    Run = new RunSummaryDto { RunId = "run", Status = "in_progress", BalanceVersionId = _balanceVersionId }
                },
                StateChanges = JsonSerializer.SerializeToElement(new
                {
                    storage = new object[5],
                    active_equipment = new { instance_id = Guid.NewGuid(), current_level = 3 },
                    buffs = new object[0],
                    run = new { forge_stage = 3 }
                })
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
