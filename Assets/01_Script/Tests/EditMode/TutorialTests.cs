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
