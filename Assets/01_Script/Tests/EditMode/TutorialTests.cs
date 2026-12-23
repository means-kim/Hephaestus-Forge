using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using NUnit.Framework;

public class TutorialTests
{
    private TutorialManager _tutorial;
    private TutorialUseCase _actions;
    private TutorialDisplayQueue _queue;
    private BuffManager _buffs;
    private RequestStatusManager _status;

    [SetUp]
    public void SetUp()
    {
        _status = new RequestStatusManager();
        _buffs = new BuffManager(_status, new BuffTimer(() => 0));
        _tutorial = new TutorialManager(_buffs);
        _actions = new TutorialUseCase(_tutorial, _status);
        _queue = new TutorialDisplayQueue();
        _actions.Bind(_queue.Load, _queue.Enqueue, () => _queue.Close(true));
    }

    [Test]
    public void UnboundViewDoesNotReceiveHistoryHintsOrFirstStrike()
    {
        int calls = 0;
        void Load(string[] ids, bool skipped) => calls++;
        void Queue(string[] ids) => calls++;
        void Strike() => calls++;

        _actions.Bind(Load, Queue, Strike);
        _actions.Unbind(Load, Queue, Strike);
        _tutorial.Load(new TutorialHistoryDto());
        _actions.Enhanced(new EnhanceResultDto { LevelAfter = 1 }, true, false, TutorialTrigger.Storage);

        Assert.AreEqual(0, calls);
        Assert.AreEqual("T06", _queue.Current);
    }

    [Test]
    public void FirstStrikeWaitsForHistoryAndCannotBeSavedByClient()
    {
        _actions.Notify(TutorialTrigger.Storage);
        Assert.IsNull(_queue.Current);
        Assert.IsFalse(_actions.CanStrike);
        _tutorial.Load(new TutorialHistoryDto());
        Assert.IsTrue(_actions.CanStrike);
        Assert.IsTrue(_buffs.IsTimerPaused);
        _actions.Skip();
        _actions.Complete("T01");
        Assert.IsNull(_tutorial.Changes(out _));
        Assert.AreEqual("T01", _queue.Current);
        _actions.Enhanced(new EnhanceResultDto { LevelAfter = 1 }, true, false, TutorialTrigger.None);
        Assert.AreEqual("T06", _queue.Current);
        Assert.IsFalse(_buffs.IsTimerPaused);
        Assert.IsTrue(_actions.AllowsOtherInput);
        string payload = JsonSerializer.Serialize(_tutorial.Changes(out _));
        StringAssert.DoesNotContain("first_completed", payload);
        StringAssert.DoesNotContain("T01", payload);
    }

    [Test]
    public void MenuInputWaitsForFirstSuccessAndUnlockInEitherOrder()
    {
        Assert.IsFalse(_actions.AllowsOtherInput);
        _tutorial.Load(new TutorialHistoryDto());
        using (_status.LockInput())
        {
            Assert.IsFalse(_actions.CanStrike);
            Assert.IsFalse(_actions.AllowsOtherInput);
        }
        Assert.IsTrue(_actions.CanStrike);
        Assert.IsFalse(_actions.AllowsOtherInput);
        using (_status.LockInput())
        {
            _tutorial.FirstConfirmed();
            Assert.IsFalse(_actions.AllowsOtherInput);
        }
        Assert.IsTrue(_actions.AllowsOtherInput);
        _tutorial.Leave();
        Assert.IsFalse(_actions.AllowsOtherInput);
    }

    [Test]
    public void CompletionDuringSaveSurvivesLateReplyAndSkipSurvivesNewRun()
    {
        _tutorial.Load(new TutorialHistoryDto { FirstCompleted = true, Completed = new[] { "T02" } });
        _tutorial.Observe(TutorialTrigger.None, 15);
        _tutorial.Observe(TutorialTrigger.None, 15);
        CollectionAssert.AreEqual(new[] { "T04", "T05" }, _tutorial.Changes(out int revision).Pending);
        Assert.AreEqual("T04", _queue.Current);
        _actions.Complete(_queue.Close(false));
        _tutorial.Saved(revision);
        Assert.AreEqual("T05", _queue.Current);
        CollectionAssert.AreEqual(new[] { "T04" }, _tutorial.Changes(out _).Completed);
        Assert.IsTrue(_queue.Skip());
        _actions.Skip();
        var delta = _tutorial.Changes(out int latest);
        Assert.IsEmpty(delta.Pending);
        Assert.IsTrue(delta.Skipped);
        _tutorial.Saved(latest);
        Assert.IsNull(_tutorial.Changes(out _));
        _tutorial.Leave();
        _tutorial.Load(new TutorialHistoryDto { FirstCompleted = true, Skipped = delta.Skipped });
        _tutorial.Observe(TutorialTrigger.Codex, 99);
        Assert.IsNull(_queue.Current);
        Assert.IsTrue(_actions.AllowsOtherInput);
    }

    [Test]
    public void ReloadDuringPlusFifteenKeepsActiveGuideAheadOfStorage()
    {
        var history = new TutorialHistoryDto { FirstCompleted = true, Completed = new[] { "T02" } };
        _tutorial.Load(history);
        _tutorial.Observe(TutorialTrigger.None, 15);
        Assert.AreEqual("T04", _queue.Current);
        _tutorial.Load(history);
        Assert.AreEqual("T04", _queue.Current);
        _actions.Complete(_queue.Close(false));
        Assert.AreEqual("T05", _queue.Current);
        _tutorial.Load(history);
        Assert.AreEqual("T05", _queue.Current);
        _actions.Complete(_queue.Close(false));
        Assert.IsNull(_queue.Current);
    }

    [Test]
    public void ProgressQueuesEachGuideOnce()
    {
        _tutorial.Load(new TutorialHistoryDto { FirstCompleted = true });
        _actions.Enhanced(new EnhanceResultDto { LevelAfter = 5 }, false, false, TutorialTrigger.Growth);
        Assert.AreEqual("T02", _queue.Current);
        _actions.Purchased(new ShopResponseDto
        {
            RelicId = "R01",
            Synergy = new SynergyChangeDto { Discovered = new[] { "S01" }, Activated = new[] { new SynergyActivationDto() } }
        }, TutorialTrigger.Ether);
        _actions.Enhanced(new EnhanceResultDto { IsDestroyed = true }, false, true, TutorialTrigger.None);
        _actions.Notify(TutorialTrigger.Storage | TutorialTrigger.Codex);
        _tutorial.Observe(TutorialTrigger.None, 99);
        CollectionAssert.AreEqual(Enumerable.Range(2, 13).Select(i => $"T{i:00}"), _tutorial.Changes(out _).Pending);
    }

    // 서버 응답 하나에서 나오는 조건을 안내 번호와 하나씩 대조한다. T06·T13은 화면을 열 때 알린다.
    [TestCase(4, "")]
    [TestCase(5, "T02")]
    [TestCase(14, "T02")]
    [TestCase(15, "T02,T04,T05")]
    [TestCase(98, "T02,T04,T05")]
    [TestCase(99, "T02,T04,T05,T14")]
    public void EnhanceLevelDecidesLevelGuides(int level, string expected)
    {
        _tutorial.Load(new TutorialHistoryDto { FirstCompleted = true });
        Watch().Enhance(new EnhanceResultDto { LevelAfter = level });
        Assert.AreEqual(expected, Pending());
    }

    // 강화 응답을 잃고 다시 들어오면 회차 최고 단계와 활성 장비에서 빠진 안내를 채운다.
    [TestCase(4, 4, "", "", "")]
    [TestCase(5, 0, "", "", "T02")]
    [TestCase(15, 15, "", "T06", "T02,T04,T05,T06")]
    [TestCase(15, 15, "T02,T04", "", "T05")]
    [TestCase(99, 99, "", "", "T02,T04,T05,T14")]
    [TestCase(99, 99, "T02,T04,T05,T14", "", "")]
    [TestCase(99, 0, "", "", "T02,T04,T05")]
    [TestCase(99, 98, "", "", "T02,T04,T05")]
    public void LostReplyRestoresLevelGuides(int highest, int active, string completed, string pending, string expected)
    {
        Restore(highest, active, completed, pending, false);
        Assert.AreEqual(expected, Pending());
        // 다시 맞추기가 겹쳐도 안내를 늘리거나 순서를 바꾸지 않는다.
        Restore(highest, active, completed, pending, false);
        Assert.AreEqual(expected, Pending());
        foreach (string id in Ids(expected))
        {
            Assert.AreEqual(id, _queue.Current);
            _actions.Complete(_queue.Close(false));
        }
        Assert.IsNull(_queue.Current);
    }

    [Test]
    public void SkippedAccountRestoresWithoutGuides()
    {
        Restore(99, 99, "", "", true);
        Assert.IsNull(_queue.Current);
        Assert.IsNull(_tutorial.Changes(out _)?.Pending.FirstOrDefault());
    }

    // 최종 강화의 성공은 100, 파괴는 99로 온다. 둘 다 최종 강화 안내를 새로 띄우지 않는다.
    [TestCase(100, false)]
    [TestCase(99, true)]
    public void FinalResultDoesNotOpenFinalGuide(int level, bool destroyed)
    {
        _tutorial.Load(new TutorialHistoryDto { FirstCompleted = true });
        Watch().Enhance(new EnhanceResultDto
        {
            IsFinal = true,
            IsCleared = !destroyed,
            IsDestroyed = destroyed,
            LevelBefore = 99,
            LevelAfter = level
        });
        CollectionAssert.DoesNotContain(Ids(Pending()), "T14");
    }

    private void Restore(int highest, int active, string completed, string pending, bool skipped)
    {
        _tutorial.Restore(JsonSerializer.SerializeToElement(new
        {
            tutorial = new { first_completed = true, completed = Ids(completed), pending = Ids(pending), skipped },
            run = new { highest_level = highest, forge_stage = 1 },
            active_equipment = new { instance_id = System.Guid.NewGuid(), current_level = active }
        }));
    }

    private static string[] Ids(string ids) => ids.Split(',').Where(id => id != "").ToArray();

    [TestCase(@"{""level_after"":1,""codex_events"":[]}", "")]
    [TestCase(@"{""level_after"":1,""codex_events"":[{""registered_ids"":[],""completed_categories"":[""buff""]}]}", "")]
    [TestCase(@"{""level_after"":1,""codex_events"":[{""registered_ids"":[""EQ-002""]}]}", "T03")]
    [TestCase(@"{""level_after"":3,""is_destroyed"":true,""buff_events"":[]}", "T11")]
    [TestCase(@"{""level_after"":3,""is_destroyed"":true,""buff_events"":[{""type"":""acquire"",""reason"":""destroyed""}]}", "T11,T12")]
    [TestCase(@"{""level_after"":3,""buff_events"":[{""type"":""expire"",""reason"":""destroyed""}]}", "")]
    public void EnhanceResponseDecidesOtherGuides(string json, string expected)
    {
        _tutorial.Load(new TutorialHistoryDto { FirstCompleted = true });
        Watch().Enhance(JsonSerializer.Deserialize<EnhanceResultDto>(json));
        Assert.AreEqual(expected, Pending());
    }

    [TestCase(@"{""refreshed_slots"":[]}", "")]
    [TestCase(@"{""relic_id"":""R01"",""ether_delta"":-3}", "T08")]
    [TestCase(@"{""relic_id"":""R01"",""ether_delta"":2}", "T07,T08")]
    [TestCase(@"{""relic_id"":""R01"",""synergy"":{""discovered"":[""SA01""],""activated"":[]}}", "T08,T09")]
    [TestCase(@"{""relic_id"":""R01"",""synergy"":{""discovered"":[],""activated"":[{}]}}", "T08,T10")]
    public void PurchaseResponseDecidesRelicGuides(string json, string expected)
    {
        _tutorial.Load(new TutorialHistoryDto { FirstCompleted = true });
        _actions.Purchased(JsonSerializer.Deserialize<ShopResponseDto>(json), TutorialTrigger.None);
        Assert.AreEqual(expected, Pending());
    }

    // 직접·보관·일괄·자동 판매가 모두 이 연출을 지난다. 상한에 막혀 실제로 받지 못한 에테르는 세지 않는다.
    [TestCase(0, 0, "")]
    [TestCase(0, 2, "")]
    [TestCase(2, 0, "T07")]
    public void SaleGuidesOnlyWhenEtherIsReceived(int ether, int overflow, string expected)
    {
        _tutorial.Load(new TutorialHistoryDto { FirstCompleted = true });
        Watch();
        var summary = new SaleSummary(
            new SellResponseDto { TotalEther = ether, EtherOverflow = overflow },
            new CurrencyBalance(new CurrencySnapshotDto { Ether = ether }));
        _sale.ExecuteAsync(summary).GetAwaiter().GetResult();
        Assert.AreEqual(expected, Pending());
    }

    // 규칙을 등록하지 않은 버전과 잘못 등록한 버전은 지금의 순서와 조건을 그대로 쓴다.
    [TestCase("missing", false)]
    [TestCase("count", true)]
    [TestCase("order", true)]
    [TestCase("first", true)]
    [TestCase("trigger", true)]
    [TestCase("level", true)]
    [TestCase("final", true)]
    [TestCase("key", true)]
    [TestCase("type", true)]
    public void UnusableRulesKeepCurrentGuides(string problem, bool hasError)
    {
        var rows = CreateRules();
        switch (problem)
        {
            case "missing": rows.Clear(); break;
            case "count": rows.RemoveAt(5); break;
            case "order": rows[2]["display_order"] = 2; break;
            case "first": rows[0]["display_order"] = 99; break;
            case "trigger": rows[2]["trigger"] = "unknown"; break;
            case "level": rows[2]["required_level"] = 3; break;
            case "final": rows[13]["trigger"] = "codex"; break;
            case "key": rows[2]["presentation_key"] = "T15"; break;
            case "type": rows[2]["display_order"] = "3"; break;
        }
        var master = CreateMaster("test", rows);
        var tutorial = new TutorialManager(_buffs, master);
        Assert.AreEqual(hasError, tutorial.Rules.Error != null);
        tutorial.Load(new TutorialHistoryDto { FirstCompleted = true });
        tutorial.Observe(TutorialTrigger.Growth, 15);
        CollectionAssert.AreEqual(new[] { "T02", "T03", "T04", "T05" }, tutorial.Changes(out _).Pending);
        Assert.AreEqual("T03", tutorial.Rules.GetPresentationKey("T03"));
    }

    // 기본 규칙을 그대로 등록해도 결과가 같고, 바꾼 버전에서는 조건과 순서, 연출이 함께 바뀐다.
    [Test]
    public void RegisteredRulesFollowRunVersion()
    {
        var master = CreateMaster("same", CreateRules());
        var tutorial = new TutorialManager(_buffs, master);
        Assert.IsNull(tutorial.Rules.Error);
        Assert.AreSame(tutorial.Rules, tutorial.Rules);
        CollectionAssert.AreEqual(
            TutorialRuleSet.Default.Find((TutorialTrigger)511, 99, true),
            tutorial.Rules.Find((TutorialTrigger)511, 99, true));

        var rows = CreateRules();
        rows[1]["required_level"] = 7;
        rows[4]["display_order"] = 1.5m;
        rows.ForEach(row => row["display_order"] = (int)(System.Convert.ToDecimal(row["display_order"]) * 10));
        rows[13]["display_order"] = 25;
        rows[2]["presentation_key"] = "T13";
        SetRules(master, "changed", rows);
        Assert.AreEqual("T13", tutorial.Rules.GetPresentationKey("T03"));

        var queue = new TutorialDisplayQueue();
        tutorial.Loaded += (completed, skipped) =>
        {
            queue.UseRules(tutorial.Rules);
            queue.Load(completed, skipped);
        };
        tutorial.Queued += queue.Enqueue;
        tutorial.Load(new TutorialHistoryDto { FirstCompleted = true });
        tutorial.Observe(TutorialTrigger.None, 6);
        Assert.IsNull(queue.Current);
        queue.SetFinalReady(false);
        tutorial.Observe(TutorialTrigger.Growth, 99);
        // 준비되지 않은 T14는 건너뛰고, 준비되면 자기 차례에 보인다.
        foreach (string id in new[] { "T05", "T02", "T03" })
        {
            Assert.AreEqual(id, queue.Close(false));
        }
        Assert.AreEqual("T04", queue.Current);
        queue.SetFinalReady(true);
        Assert.AreEqual("T04", queue.Close(false));
        Assert.AreEqual("T14", queue.Close(false));
    }

    private static List<Dictionary<string, object>> CreateRules()
    {
        var triggers = new[] { "first_strike", "level", "growth", "level", "level", "storage", "ether", "purchase",
            "discovery", "activation", "destruction", "destruction_buff", "codex", "final_ready" };
        return triggers.Select((trigger, index) => new Dictionary<string, object>
        {
            ["tutorial_id"] = $"T{index + 1:00}",
            ["display_order"] = index + 1,
            ["trigger"] = trigger,
            ["required_level"] = index == 1 ? 5 : trigger == "level" ? 15 : 0,
            ["presentation_key"] = $"T{index + 1:00}"
        }).ToList();
    }

    private static MasterDataManager CreateMaster(
        string version, List<Dictionary<string, object>> rows)
    {
        var master = new MasterDataManager(null, null, null);
        SetRules(master, version, rows);
        return master;
    }

    private static void SetRules(MasterDataManager master, string version,
        List<Dictionary<string, object>> rows)
    {
        var rules = rows.Select((row, index) => new BalanceRuleDto
        {
            SystemType = TutorialRuleDto.SystemType,
            ContentId = TutorialRuleDto.ContentId,
            RuleLevel = index + 1,
            RuleData = JsonSerializer.SerializeToElement(row)
        }).ToList();
        typeof(MasterDataManager).GetProperty(nameof(MasterDataManager.Rules)).GetSetMethod(true)
            .Invoke(master, new object[] { new BalanceRuleSet(version, rules) });
    }

    private PlaySaleEffectUseCase _sale;

    private WatchTutorialUseCase Watch()
    {
        var config = JsonSerializer.SerializeToElement(new CurrencyConfigDto { MaxGold = 1000, MaxEther = 999 });
        var rule = new BalanceRuleDto
        {
            SystemType = "currency",
            ContentId = CurrencyConfigDto.ContentId,
            RuleData = config
        };
        var masterData = new MasterDataManager(null, null, null);
        typeof(MasterDataManager).GetProperty(nameof(MasterDataManager.Rules)).GetSetMethod(true)
            .Invoke(masterData, new object[] { new BalanceRuleSet("test", new[] { rule }.ToList()) });
        var currency = new CurrencyManager(masterData);
        _sale = new PlaySaleEffectUseCase(null, new ShowCurrencyChangesUseCase(currency), null);
        return new WatchTutorialUseCase(_actions, new PlayEnhanceEffectUseCase(null, null, null, null, null, null), _sale);
    }

    private string Pending() => string.Join(",", _tutorial.Changes(out _)?.Pending ?? new string[0]);

    [Test]
    public void PauseDuringFirstGuideKeepsOtherInputBlockedAfterReturn()
    {
        _tutorial.Load(new TutorialHistoryDto());
        var paused = _status.LockInput();
        var clock = _buffs.PauseTimer();
        Assert.IsFalse(_actions.CanStrike);
        Assert.IsFalse(_actions.AllowsOtherInput);
        // 정지 중 재동기화가 와도 안내와 버프 정지를 겹쳐 잡지 않는다.
        _tutorial.Load(new TutorialHistoryDto());
        paused.Dispose();
        clock.Dispose();
        Assert.IsTrue(_buffs.IsTimerPaused);
        Assert.IsTrue(_actions.CanStrike);
        Assert.IsFalse(_actions.AllowsOtherInput);
        _tutorial.FirstConfirmed();
        Assert.IsFalse(_buffs.IsTimerPaused);
        Assert.IsTrue(_actions.AllowsOtherInput);
        Assert.IsNull(_queue.Current);
    }
}
