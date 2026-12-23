using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEngine.TestTools;
using Phase = EndingSequence.Phase;

// 저장소는 같은 회차 스냅샷을 공유한다. 판정과 지급은 미리 정한 응답으로 대체한다.
public sealed class FullRunTests
{
    private Save _save;
    private RunManager _runs;
    private RunEndManager _end;
    private RunResultManager _results;
    private RunResultChoiceManager _choices;
    private GameFlowManager _flow;
    private RequestStatusManager _status;
    private BuffManager _buffs;
    private EquipmentManager _equipment;
    private StorageManager _storage;
    private RunStateManager _state;
    private RelicManager _relics;
    private SynergyManager _synergy;
    private CurrencyManager _currency;
    private ShopManager _shop;
    private CodexManager _codex;
    private SellManager _sell;
    private EnhanceManager _enhance;
    private int _over;
    private int _left;

    [SetUp]
    public void SetUp() => Initialize(new Save());

    private void Initialize(Save save)
    {
        _save = save;
        _over = _left = 0;
        var master = Master();
        _status = new RequestStatusManager();
        _buffs = new BuffManager(_status, new BuffTimer(() => 0));
        _equipment = new EquipmentManager(master);
        _currency = new CurrencyManager(master);
        _relics = new RelicManager(master, null, _status);
        _synergy = new SynergyManager(master, _relics);
        _codex = save.Codex == null ? null : new CodexManager(master, null, _buffs, _status, null, _relics);
        _shop = new ShopManager(new Store(_save), master, _status, _currency, _relics, _synergy, _buffs, _codex);
        _state = new RunStateManager(_currency, _equipment, _relics, _synergy, _buffs, _shop, _codex);
        _sell = new SellManager(null, master, _status, _currency, _equipment, _relics, _buffs, _shop, _state);
        _storage = new StorageManager(new Exchange(_save), master, _equipment, _buffs, _sell, _shop,
            _currency, _relics, _synergy, _status);
        var version = new RunVersion();
        var requests = new GameRequestManager(null, null, null, version);
        _enhance = new EnhanceManager(new Forge(_save), master, requests, _status, _currency,
            _equipment, _buffs, _sell, _state, () => _save.Clock);
        _runs = new RunManager(new Runs(_save), version, master, requests, _status, _buffs, _enhance, _state);
        _results = new RunResultManager();
        _end = new RunEndManager(requests, _runs, _results);
        var repository = new Flow(_save);
        _choices = new RunResultChoiceManager(_results, _runs, version, repository, entry => entry.RunResult);
        _flow = new GameFlowManager(repository, requests, _runs, _state, _status);
        _flow.Abandoned += _choices.ReceiveEnd;
        _flow.PlayGameOver = () =>
        {
            _over++;
            return UniTask.CompletedTask;
        };
        _runs.Left += () => _left++;
    }

    [UnityTest]
    public IEnumerator StaleReplacementReturnsToUpdatedRun() => UniTask.ToCoroutine(async () =>
    {
        await _runs.StartAsync();
        await WaitForReadyAsync();
        await HitAsync();
        string id = _runs.Run.RunId;
        Guid sword = _equipment.Active.InstanceId;
        _runs.Leave();
        await RestartAsync(id, true);
        long? checkedVersion = _runs.Saved.SaveVersion;

        // 타이틀 조회 뒤 같은 검의 다음 강화가 서버에서 확정됐다.
        _save.Level = _save.Highest = 2;
        _save.Version++;
        try
        {
            await _runs.StartAsync();
            Assert.Fail("낡은 저장 버전으로 기존 회차를 교체했습니다.");
        }
        catch (RunRejectedException)
        {
            Assert.IsFalse(_runs.IsPlaying);
            Assert.IsNull(_results.Current);
        }

        Assert.IsTrue((await _runs.CheckAsync()).HasRunInProgress);
        Assert.AreEqual(checkedVersion + 1, _runs.Saved.SaveVersion);
        await _runs.ResumeAsync();
        await WaitForReadyAsync();
        Assert.AreEqual(1, _save.Starts);
        Assert.AreEqual(id, _runs.Run.RunId);
        Assert.AreEqual(sword, _equipment.Active.InstanceId);
        Assert.AreEqual(2, _equipment.Active.CurrentLevel);
        await HitAsync();
        Assert.AreEqual(3, _equipment.Active.CurrentLevel);
    });

    [UnityTest]
    public IEnumerator ClearAfterTradeResumeAndRetry() => UniTask.ToCoroutine(async () =>
    {
        Assert.IsNull((await _runs.CheckAsync()).Run);
        await _runs.StartAsync();
        await WaitForReadyAsync();
        string id = _runs.Run.RunId;
        Guid first = _equipment.Active.InstanceId;
        await HitAsync();
        Assert.AreEqual(1, _equipment.Active.CurrentLevel);
        await SellAsync();
        Assert.AreNotEqual(first, _equipment.Active.InstanceId);
        Assert.AreEqual(3, _currency.Balance.Ether);
        Assert.IsTrue(_shop.SetOpen(true));
        var offer = _shop.Snapshot;
        var purchase = await _shop.PurchaseAsync(offer.ShopVersion, offer.Slots[0], null, _ => UniTask.CompletedTask);
        Assert.AreEqual("R01", purchase.Result.RelicId);
        Assert.IsTrue(_shop.SetOpen(false));
        AssertPurchase();
        Guid sword = _equipment.Active.InstanceId;
        Guid spare = Guid.Empty;
        for (int level = 1; level <= 99; level++)
        {
            await HitAsync();
            Assert.AreEqual(level, _equipment.Active.CurrentLevel);
            if (level == 5)
            {
                spare = await StoreAndSwapAsync(id, sword);
            }
            if (level == 50)
            {
                _runs.Leave();
                Assert.IsTrue(_status.IsInputLocked);
                Assert.IsTrue(_buffs.IsTimerPaused);
                await _runs.ResumeAsync();
                await WaitForReadyAsync();
                Assert.AreEqual(id, _runs.Run.RunId);
                Assert.AreEqual(sword, _equipment.Active.InstanceId);
                Assert.AreEqual(50, _equipment.Active.CurrentLevel);
                AssertSpare(spare);
                AssertPurchase();
                AssertReady();
            }
        }
        Assert.AreEqual(2, _left);
        Assert.AreEqual(EnhanceState.TargetReached, _enhance.State);
        // 최종 요청을 보내기 전에 종료한다. 새 관리자는 저장된 장비와 구매 내역만 받는다.
        await RestartAsync(id, true);
        await _runs.ResumeAsync();
        await WaitForReadyAsync();
        Assert.AreEqual(id, _runs.Run.RunId);
        Assert.AreEqual(sword, _equipment.Active.InstanceId);
        Assert.AreEqual(99, _equipment.Active.CurrentLevel);
        Assert.AreEqual(7, _state.ForgeStage);
        Assert.IsFalse(_buffs.IsTimerPaused);
        AssertSpare(spare);
        AssertPurchase();
        Assert.AreEqual(EnhanceBlock.Unavailable, _enhance.Judge(false));
        Assert.Zero(_enhance.Cost);
        Assert.AreEqual(EnhanceBlock.None, _enhance.Judge(true));
        var ending = await ClearAsync(id);
        var playback = ending.Playback();
        Assert.IsTrue(playback.Full);
        var sequence = new EndingSequence(Phase.Birth, playback.Full);
        sequence.Tick(7);
        sequence.ReadInput(true, true);
        Assert.AreEqual(Phase.Detail, sequence.Current);
        sequence.ReadInput(false, false);
        sequence.ReadInput(true, true);
        Assert.AreEqual(Phase.Codex, sequence.Current);
        Assert.IsEmpty(_save.Phases);
        Assert.IsTrue(sequence.CompleteCodex());
        Assert.AreEqual(Phase.Story, sequence.Current);
        await ending.AdvanceAsync(id, "ending");
        sequence.Tick(8);
        ending = await RestartAsync(id);
        Assert.AreEqual("ending", ending.Playback().Phase);
        Assert.IsFalse(await _choices.ChooseAsync(id, true));
        sequence = new EndingSequence(Phase.Story, false);
        sequence.Tick(20);
        Assert.AreEqual(Phase.Credits, sequence.Current);
        await ending.AdvanceAsync(id, "credits");
        sequence.Tick(5);
        ending = await RestartAsync(id);
        Assert.AreEqual("credits", ending.Playback().Phase);
        Assert.IsFalse(await _choices.ChooseAsync(id, true));
        sequence = new EndingSequence(Phase.Credits, false);
        sequence.Tick(sequence.CreditSeconds);
        Assert.AreEqual(Phase.Done, sequence.Current);
        await ending.AdvanceAsync(id, "result");
        ending = await RestartAsync(id);
        Assert.IsNull(ending.Playback());
        Assert.IsTrue(_results.Current.CompletedCodex);
        CollectionAssert.AreEqual(new[] { "ending", "credits", "result" }, _save.Phases);
        await RetryAsync(id, "cleared");
    });

    [UnityTest]
    public IEnumerator CancelledHoldResumesThroughDefenseAndRetry() => UniTask.ToCoroutine(async () =>
    {
        _save.Start();
        _save.Level = _save.Highest = 99;
        _save.Final = FinalOutcome.Defense;
        string id = _save.Id;
        Guid sword = _save.Sword;
        using var hold = CreateFinalHold(null);
        await _runs.ResumeAsync();
        await WaitForReadyAsync();
        hold.Press();
        hold.Advance(1.2f);
        hold.Cancel();
        _runs.Leave();
        var entry = await _runs.CheckAsync();
        Assert.IsTrue(entry.HasRunInProgress);
        _choices.RestoreCheck(entry);
        Assert.IsNull(_results.Current);
        await _runs.ResumeAsync();
        await WaitForReadyAsync();
        hold.Advance(2);
        Assert.IsEmpty(_save.Attempts);
        CollectionAssert.Contains(_relics.GetEquippedIds(), "R11");
        Assert.AreEqual(id, _runs.Run.RunId);
        Assert.AreEqual(sword, _equipment.Active.InstanceId);

        await hold.CompleteAsync();
        Assert.AreEqual(1, _save.Attempts.Count);
        Assert.IsTrue(_runs.IsPlaying);
        Assert.AreEqual(EnhanceBlock.None, _enhance.Judge(true));
        CollectionAssert.DoesNotContain(_relics.GetEquippedIds(), "R11");
        _save.Final = FinalOutcome.Clear;
        await hold.CompleteAsync();
        Assert.AreEqual(2, _save.Attempts.Distinct().Count());
        Assert.IsFalse(_runs.IsPlaying);
        var ending = new EndingProgressManager(_results, new Progress(_save));
        Assert.AreEqual("birth", ending.Playback().Phase);
        // 엔딩 순서는 기존 완주 시험에서 검증한다. 여기서는 완료 신호 뒤 새 회차까지 확인한다.
        await ending.AdvanceAsync(id, "result");
        await RetryAsync(id, "cleared");
        hold.Advance(2);
        Assert.AreEqual(2, _save.Attempts.Count);
        Assert.Zero(_over);
    });

    [UnityTest]
    public IEnumerator LateFinalRevealCannotLeaveNewRunAfterTitle() => UniTask.ToCoroutine(async () =>
    {
        _save.Start();
        _save.Level = _save.Highest = 99;
        string id = _save.Id;
        var reveal = new UniTaskCompletionSource();
        bool revealing = false;
        using var hold = CreateFinalHold(_ =>
        {
            revealing = true;
            return reveal.Task;
        });
        await _runs.ResumeAsync();
        await WaitForReadyAsync();
        var pending = hold.CompleteAsync();
        try
        {
            for (int i = 0; i < 10 && !revealing; i++)
            {
                await UniTask.DelayFrame(1);
            }
            Assert.IsTrue(revealing);
            Assert.IsTrue(_status.IsInputLocked);
            Assert.IsNull(_results.Current);
            hold.Cancel();
            _runs.Leave();
            Assert.AreEqual("birth", _results.Current.Report.EndingPhase);
            // 본편 전 종료의 타이틀 조회는 birth를 싣지 않는다. 같은 관리자로 새 회차를 시작한다.
            _choices.RestoreCheck(await _runs.CheckAsync());
            Assert.IsNull(_results.Current);
            await _runs.StartAsync();
            Assert.AreNotEqual(id, _runs.Run.RunId);
        }
        finally
        {
            reveal.TrySetResult();
            await pending;
        }
        Assert.IsTrue(_runs.IsPlaying, "이전 최종 연출 완료가 새 회차를 종료했습니다.");
        Assert.AreEqual(1, _left);
        await WaitForReadyAsync();
        Assert.AreEqual(1, _save.Attempts.Count);
        Assert.IsEmpty(_save.Phases);
        Assert.IsNull(_results.Current);
        Assert.AreEqual(0, _equipment.Active.CurrentLevel);
        await HitAsync();
        Assert.AreEqual(1, _equipment.Active.CurrentLevel);
    });

    private FinalHold CreateFinalHold(Func<EnhancePresentationPlan, UniTask> reveal)
    {
        var time = new PlayTimeManager(null, _runs, _buffs, _status, new PausableClock(() => _save.Clock));
        var play = new PlayEnhanceEffectUseCase(_enhance, _currency, _sell, null, null, null);
        // 모의 저장소가 생략한 RunEnded 통지를 타격 시작 시점에 연결한다.
        play.StrikeRequested += _ =>
        {
            if (_save.Result != null)
            {
                _end.Keep(_runs.Run.RunId, _save.Result);
            }
        };
        play.BuffRequested += reveal;
        return new FinalHold(new FinalEnhanceUseCase(_enhance, time, _runs, play));
    }

    // HoldButtonViewTests와 같은 방식으로 uGUI 참조 없이 버튼에 입력과 경과 시간을 보낸다.
    private sealed class FinalHold : IDisposable
    {
        private const BindingFlags Fields = BindingFlags.NonPublic | BindingFlags.Instance;
        private readonly UnityEngine.GameObject _root = new("FullRunHold", typeof(UnityEngine.RectTransform));
        private readonly HoldButtonView _button;
        private readonly MethodInfo _down = typeof(HoldButtonView).GetMethod("OnPointerDown");
        private readonly MethodInfo _advance = typeof(HoldButtonView).GetMethod("Advance", Fields);
        private UniTask _pending;
        private int _completed;

        public FinalHold(FinalEnhanceUseCase final)
        {
            _button = _root.AddComponent<HoldButtonView>();
            var fill = typeof(HoldButtonView).GetField("_fill", Fields);
            fill.SetValue(_button, _root.AddComponent(fill.FieldType));
            _button.Completed += () =>
            {
                _completed++;
                _pending = final.ExecuteAsync();
            };
        }

        public void Press()
        {
            var pointer = Activator.CreateInstance(_down.GetParameters()[0].ParameterType, new object[] { null });
            _down.Invoke(_button, new[] { pointer });
        }

        public void Advance(float seconds) => _advance.Invoke(_button, new object[] { seconds });
        public void Cancel() => _button.CancelHold();

        public UniTask CompleteAsync()
        {
            int before = _completed;
            Press();
            Advance(1.5f);
            Assert.AreEqual(before + 1, _completed);
            return _pending;
        }

        public void Dispose() => UnityEngine.Object.DestroyImmediate(_root);
    }

    [UnityTest]
    public IEnumerator InterruptedFinalBeforeCommitWaitsForFreshAttempt() => UniTask.ToCoroutine(async () =>
    {
        _save.Start();
        _save.Level = _save.Highest = 98;
        string id = _save.Id;
        Guid sword = _save.Sword;
        await _runs.ResumeAsync();
        await WaitForReadyAsync();
        await HitAsync();
        Assert.AreEqual(EnhanceBlock.None, _enhance.Judge(true));
        _save.Final = FinalOutcome.Interrupted;
        Guid lost = Guid.NewGuid();
        var callbacks = new List<string>();
        UniTask Record(string stage)
        {
            callbacks.Add(stage);
            return UniTask.CompletedTask;
        }
        UniTask Strike(EnhancePresentationPlan plan) => Record("strike");
        UniTask Reveal(EnhancePresentationPlan plan) => Record("reveal");
        try
        {
            await _enhance.EnhanceFinalAsync(lost, null, Strike, Reveal);
            Assert.Fail("확정 전 요청 중단을 예상했습니다.");
        }
        catch (RequestAbandonedException)
        {
            _runs.Leave();
        }
        Assert.IsEmpty(callbacks);
        Assert.IsNull(_results.Current);
        Assert.IsTrue(_status.IsInputLocked);
        Assert.IsTrue(_buffs.IsTimerPaused);
        await _runs.ResumeAsync();
        await WaitForReadyAsync();
        Assert.AreEqual(sword, _equipment.Active.InstanceId);
        Assert.AreEqual(99, _equipment.Active.CurrentLevel);
        Assert.AreEqual(EnhanceBlock.Unavailable, _enhance.Judge(false));
        Assert.AreEqual(EnhanceBlock.None, _enhance.Judge(true));
        CollectionAssert.AreEqual(new[] { lost }, _save.Attempts);
        _save.Final = FinalOutcome.Clear;
        Guid fresh = Guid.NewGuid();
        var reply = await _enhance.EnhanceFinalAsync(fresh, null, Strike, Reveal);
        CollectionAssert.AreEqual(new[] { lost, fresh }, _save.Attempts);
        CollectionAssert.AreEqual(new[] { "strike", "reveal" }, callbacks);
        Assert.AreEqual(id, reply.RunResult.RunId);
        Assert.AreEqual(EnhanceState.Cleared, _enhance.State);
        _end.Keep(id, reply.RunResult);
        _runs.Leave();
        Assert.AreEqual("birth", _results.Current.Report.EndingPhase);
    });

    [UnityTest]
    public IEnumerator DefenseThenDestructionResumesWithInheritedSword() => UniTask.ToCoroutine(async () =>
    {
        _save.Start();
        _save.Level = _save.Highest = 99;
        _save.Final = FinalOutcome.Defense;
        string id = _save.Id;
        Guid sword = _save.Sword;
        await _runs.ResumeAsync();
        await WaitForReadyAsync();
        Assert.AreEqual(EnhanceBlock.None, _enhance.Judge(true));
        Guid first = Guid.NewGuid();
        CollectionAssert.Contains(_relics.GetEquippedIds(), "R11");
        var defense = await _enhance.EnhanceFinalAsync(first, null, Ignore, Ignore);
        Assert.AreEqual(first, defense.Result.AttemptId);
        Assert.AreEqual("protected", defense.Result.FinalResult);
        Assert.IsNull(defense.RunResult);
        Assert.AreEqual(sword, _equipment.Active.InstanceId);
        Assert.AreEqual(EnhanceState.TargetReached, _enhance.State);
        Assert.IsEmpty(_buffs.GetBoundEffects(sword));
        Assert.IsEmpty(_synergy.Pending);
        _runs.Leave();
        Assert.IsNull(_results.Current);
        await _runs.ResumeAsync();
        await WaitForReadyAsync();
        Assert.AreEqual(id, _runs.Run.RunId);
        Assert.AreEqual(sword, _equipment.Active.InstanceId);
        Assert.Zero(_enhance.Cost);
        Assert.AreEqual(EnhanceBlock.Unavailable, _enhance.Judge(false));
        Assert.AreEqual(EnhanceBlock.None, _enhance.Judge(true));

        CollectionAssert.DoesNotContain(_relics.GetEquippedIds(), "R11");
        Guid second = Guid.NewGuid();
        var broken = await _enhance.EnhanceFinalAsync(second, null, Ignore, Ignore);
        Assert.AreEqual(second, broken.Result.AttemptId);
        Assert.IsTrue(broken.Result.IsDestroyed);
        Assert.IsNull(broken.RunResult);
        Guid inherited = _equipment.Active.InstanceId;
        Assert.AreNotEqual(sword, inherited);
        Assert.AreEqual(broken.Result.NewEquipmentId, inherited);
        AssertInherited(inherited);
        await RestartAsync(id, true);
        await _runs.ResumeAsync();
        await WaitForReadyAsync();
        AssertInherited(inherited);
        await HitAsync();
        Assert.AreEqual(inherited, _equipment.Active.InstanceId);
        Assert.AreEqual(51, _equipment.Active.CurrentLevel);
        Assert.IsEmpty(_buffs.GetBoundEffects(inherited));
        Assert.IsEmpty(_synergy.Pending);
        Assert.AreEqual(99, _state.HighestLevel);
        AssertReady();
    });

    private void AssertInherited(Guid inherited)
    {
        Assert.IsNull(_results.Current);
        Assert.AreEqual(inherited, _equipment.Active.InstanceId);
        Assert.AreEqual(49, _equipment.Active.CurrentLevel);
        Assert.AreEqual(7, _state.ForgeStage);
        Assert.AreEqual("SB04", _buffs.GetBoundEffects(inherited).Single().SourceId);
        Assert.AreEqual(inherited.ToString(), _synergy.Pending.Single().EquipmentInstanceId);
        Assert.AreEqual(EnhanceBlock.Unavailable, _enhance.Judge(true));
        AssertReady();
    }

    [UnityTest]
    public IEnumerator LostResultReplyRestoresOnlyResultAfterNormalClear() => UniTask.ToCoroutine(async () =>
    {
        _save.Start();
        _save.Level = _save.Highest = 99;
        _save.CompleteCodexOnClear = false;
        string id = _save.Id;
        await _runs.ResumeAsync();
        await WaitForReadyAsync();
        var ending = await ClearAsync(id);
        var playback = ending.Playback();
        var sequence = new EndingSequence(Phase.Birth, playback.Categories.Length > 0, playback.Full);
        sequence.Tick(7);
        sequence.ReadInput(false, false);
        sequence.ReadInput(true, true);
        Assert.AreEqual(Phase.Story, sequence.Current);
        await ending.AdvanceAsync(id, "ending");
        sequence.Tick(20);
        Assert.AreEqual(Phase.Credits, sequence.Current);
        await ending.AdvanceAsync(id, "credits");
        sequence.Tick(sequence.CreditSeconds);
        Assert.AreEqual(Phase.Done, sequence.Current);

        // 서버만 결과 단계에 도착했다. 재조회 전에는 결과 선택을 허용하지 않는다.
        _save.LoseResultReply = true;
        await ending.AdvanceAsync(id, "result");
        Assert.AreEqual("credits", ending.Playback().Phase);
        Assert.IsFalse(await _choices.ChooseAsync(id, false));
        ending = await RestartAsync(id);
        Assert.IsNull(ending.Playback());
        Assert.AreEqual("cleared", _results.Current.Report.Status);
        Assert.IsFalse(_results.Current.CompletedCodex);
        Assert.IsTrue(await _choices.ChooseAsync(id, false));
        await RestartAsync(id);
        Assert.IsNull(_results.Current);
        Assert.IsFalse(_runs.IsPlaying);
        CollectionAssert.AreEqual(new[] { "ending", "credits", "result" }, _save.Phases);
        Assert.AreEqual(1, _save.Attempts.Count);
        await _runs.StartAsync();
        await WaitForReadyAsync();
        Assert.AreNotEqual(id, _runs.Run.RunId);
        AssertReady();
        await HitAsync();
        Assert.AreEqual(1, _equipment.Active.CurrentLevel);
    });

    [UnityTest]
    public IEnumerator QuitBeforeStoryReturnsToTitleAfterClear() => UniTask.ToCoroutine(async () =>
    {
        _save.Start();
        _save.Level = _save.Highest = 99;
        string id = _save.Id;
        await _runs.ResumeAsync();
        await WaitForReadyAsync();
        await ClearAsync(id);
        var ending = await RestartAsync(id);
        Assert.IsNull(ending.Playback());
        Assert.IsNull(_results.Current);
        Assert.IsFalse(await _choices.ChooseAsync(id, true));
        Assert.IsEmpty(_save.Phases);
        await _runs.StartAsync();
        await WaitForReadyAsync();
        Assert.AreNotEqual(id, _runs.Run.RunId);
        AssertReady();
    });

    private async UniTask<EndingProgressManager> ClearAsync(string id)
    {
        Guid attempt = Guid.NewGuid();
        var final = await _enhance.EnhanceFinalAsync(attempt, null, Ignore, Ignore);
        Assert.AreEqual(attempt, final.Result.AttemptId);
        Assert.AreEqual(EnhanceState.Cleared, _enhance.State);
        _end.Keep(id, final.RunResult);
        Assert.IsNull(_results.Current);
        _runs.Leave();
        Assert.AreEqual(1, _left);
        Assert.Zero(_over);
        var ending = new EndingProgressManager(_results, new Progress(_save));
        Assert.AreEqual("birth", ending.Playback().Phase);
        Assert.IsFalse(await _choices.ChooseAsync(id, true));
        return ending;
    }

    private async UniTask<EndingProgressManager> RestartAsync(string id, bool inProgress = false)
    {
        Initialize(_save);
        var entry = await _runs.CheckAsync();
        Assert.AreEqual(id, entry.Run.RunId);
        Assert.AreEqual(inProgress, entry.HasRunInProgress);
        Assert.IsFalse(_runs.IsPlaying);
        _choices.RestoreCheck(entry);
        return new EndingProgressManager(_results, new Progress(_save));
    }

    private async UniTask<Guid> StoreAndSwapAsync(string id, Guid sword)
    {
        Assert.IsTrue((await _storage.StoreAsync(2, _ => UniTask.CompletedTask)).Success);
        Guid spare = _equipment.Active.InstanceId;
        Assert.AreNotEqual(sword, spare);
        Assert.AreEqual(0, _equipment.Active.CurrentLevel);
        _runs.Leave();
        await _runs.ResumeAsync();
        await WaitForReadyAsync();
        Assert.AreEqual(id, _runs.Run.RunId);
        Assert.AreEqual(spare, _equipment.Active.InstanceId);
        Assert.AreEqual(sword, _storage.Slots[2].InstanceId);
        Assert.AreEqual(5, _state.HighestLevel);
        Assert.AreEqual(2, _state.ForgeStage);
        AssertPurchase();
        // 새 검은 최초 지급 단계를 넘어야 교체할 수 있다.
        await HitAsync();
        var swap = await _storage.SwapAsync(2, _ => UniTask.FromResult(true), _ => UniTask.CompletedTask);
        Assert.IsTrue(swap.Success);
        Assert.AreEqual(sword, _equipment.Active.InstanceId);
        Assert.AreEqual(5, _equipment.Active.CurrentLevel);
        AssertSpare(spare);
        AssertPurchase();
        AssertReady();
        return spare;
    }

    private void AssertSpare(Guid spare)
    {
        Assert.AreEqual(4, _storage.Slots.EmptyCount);
        Assert.AreEqual(spare, _storage.Slots[2].InstanceId);
        Assert.AreEqual(1, _storage.Slots[2].CurrentLevel);
    }

    private void AssertPurchase()
    {
        Assert.IsTrue(_shop.Snapshot.Slots[0].IsPurchased);
        Assert.AreEqual(2, _currency.Balance.Ether);
        CollectionAssert.AreEqual(new[] { "R01" }, _relics.GetEquippedIds());
    }

    [UnityTest]
    public IEnumerator SpentCodexRefreshReturnsOnlyOnRetry() => UniTask.ToCoroutine(async () =>
    {
        _save.Codex = new CodexStateDto
        {
            Growth = new CodexGrowthDto
            {
                Registered = 20,
                Target = 55,
                CompletedCategories = new[] { "relic" },
                FreeRefreshMax = 1
            },
            Entries = Enumerable.Range(1, 20).Select(i => new CodexEntryDto
            {
                Category = "relic",
                ContentId = $"R{i:00}",
                Status = "registered",
                IsNew = i == 20
            }).ToArray()
        };
        Initialize(_save);
        await _runs.StartAsync();
        await WaitForReadyAsync();
        string id = _runs.Run.RunId;
        Assert.AreEqual(1, _shop.Snapshot.FreeRefreshRemaining);
        Assert.IsTrue(_shop.SetOpen(true));
        Assert.IsTrue((await _shop.RefreshAsync(_shop.Snapshot.ShopVersion, null)).Success);
        Assert.IsTrue(_shop.SetOpen(false));
        Assert.Zero(_shop.Snapshot.FreeRefreshRemaining);
        await HitAsync();
        _runs.Leave();

        _save.Recovery = "recoverable";
        await RestartAsync(id, true);
        await _runs.ResumeAsync();
        await UniTask.DelayFrame(4);
        Assert.AreEqual(1, _equipment.Active.CurrentLevel);
        Assert.AreEqual(1, _codex.Unread);
        Assert.AreEqual(1, _codex.Growth.FreeRefreshMax);
        Assert.Zero(_shop.Snapshot.FreeRefreshRemaining);
        Assert.IsTrue(await _flow.AbandonAsync(new PlayTimeDto()));
        await RetryAsync(id, "abandoned");
        Assert.AreEqual(20, _codex.Growth.Registered);
        Assert.AreEqual(1, _codex.Unread);
        Assert.AreEqual(1, _shop.Snapshot.FreeRefreshRemaining);
    });

    [UnityTest]
    public IEnumerator CompletedSpecialBlessingSurvivesRetry() => UniTask.ToCoroutine(async () =>
    {
        _buffs.Presentation.BeginAccount();
        var view = new BuffUseCase(_buffs);
        _save.Start();
        string id = _save.Id;

        async UniTask BreakFinalAsync(bool repeat)
        {
            _save.Level = _save.Highest = 99;
            _save.Final = FinalOutcome.Destruction;
            _save.SpecialAward = true;
            await _runs.ResumeAsync();
            await WaitForReadyAsync();
            var broken = await _enhance.EnhanceFinalAsync(Guid.NewGuid(), null, Ignore, Ignore);
            var result = broken.Result;
            Assert.IsTrue(result.IsDestroyed);
            bool normal = false, special = false;
            view.ReadPresentation(ref normal, ref special);
            Assert.IsFalse(normal);
            var plan = new BuffEffectPlan(result.BuffEvents.Count(e => e.Type == "acquire"),
                result.IsDestroyed, result.IsFinal, normal, special, result.InheritedLevel.HasValue);
            Assert.AreEqual(repeat, plan.CanSkip);
            // 화면이 끝까지 재생된 경우에만 보내는 완료 신호를 대신한다.
            if (!repeat)
            {
                view.CompletePresentation(view.PresentationSession, plan.Special);
            }
        }

        await BreakFinalAsync(false);
        _runs.Leave();
        _save.Recovery = "recoverable";
        await _runs.ResumeAsync();
        await UniTask.DelayFrame(4);
        Assert.IsTrue(await _flow.AbandonAsync(new PlayTimeDto()));
        await RetryAsync(id, "abandoned");
        _runs.Leave();
        await BreakFinalAsync(true);
        Assert.AreNotEqual(id, _runs.Run.RunId);
        Assert.IsTrue(_buffs.Presentation.Changes().Special);
    });

    [UnityTest]
    public IEnumerator ExhaustionEndsOnce() => EndRun(false);

    [UnityTest]
    public IEnumerator AbandonSkipsGameOver() => EndRun(true);

    [UnityTest]
    public IEnumerator InterruptedGameOverRestoresOnlyResult() => EndRun(false, true);

    [TestCase(false)]
    [TestCase(true)]
    public void ReconnectedResultRejectsOldConfirmationWithoutLosingInput(bool sameRun)
    {
        _save.Start();
        _results.Restore(_save.Report("abandoned", "result"));
        var reply = new UniTaskCompletionSource<RpcResponseDto<RunEntryDto>>();
        _save.PendingConfirmation = reply;
        var failures = new List<string>();
        _choices.Failed += failures.Add;
        var pending = _choices.ChooseAsync(_save.Id, false);
        Assert.IsFalse(_choices.ChooseAsync(_save.Id, true).GetAwaiter().GetResult());
        Assert.IsEmpty(failures);

        _results.Restore(null);
        if (!sameRun)
        {
            _save.Start();
        }
        _results.Restore(_save.Report("abandoned", "result"));
        Assert.IsFalse(_choices.ChooseAsync(_save.Id, true).GetAwaiter().GetResult());
        CollectionAssert.AreEqual(new[] { _save.Id }, failures);
        reply.TrySetException(new RequestAbandonedException(new TimeoutException()));
        Assert.IsFalse(pending.GetAwaiter().GetResult());
        Assert.IsNull(_runs.Saved.RunId);
        Assert.IsTrue(_choices.ChooseAsync(_save.Id, false).GetAwaiter().GetResult());
        Assert.IsNull(_results.Current);
    }

    [UnityTest]
    public IEnumerator LostAbandonReplyRestoresResultUntilTitleConfirmation() => UniTask.ToCoroutine(async () =>
    {
        _save.Start();
        string id = _save.Id;
        _save.Recovery = "recoverable";
        _save.LoseAbandonReply = true;
        await _runs.ResumeAsync();
        await UniTask.DelayFrame(4);
        Assert.IsTrue(_flow.Recovery.IsRecoverable);
        try
        {
            await _flow.AbandonAsync(new PlayTimeDto());
            Assert.Fail("포기 확정 직후 응답이 유실되어야 합니다.");
        }
        catch (RequestAbandonedException)
        {
            // 저장소 대역이 건너뛴 GameRequestManager.Interrupted의 회차 이탈을 재현한다.
            _runs.Leave();
        }
        Assert.IsNull(_results.Current);
        Assert.Zero(_over);
        await RestartAsync(id);
        Assert.AreEqual("abandoned", _results.Current.Report.Status);
        Assert.IsTrue(_results.Current.CanChoose);
        Assert.IsTrue(await _choices.ChooseAsync(id, false));
        Assert.IsNull(_results.Current);
        Assert.IsFalse(_runs.IsPlaying);
        await RestartAsync(id);
        Assert.IsNull(_results.Current);
        Assert.AreEqual(1, _save.Starts);
        Assert.AreEqual(1, _save.Abandons);
        await _runs.StartAsync();
        await WaitForReadyAsync();
        Assert.AreNotEqual(id, _runs.Run.RunId);
        await HitAsync();
        Assert.AreEqual(1, _equipment.Active.CurrentLevel);
    });

    private IEnumerator EndRun(bool abandon, bool interrupt = false) => UniTask.ToCoroutine(async () =>
    {
        await _runs.StartAsync();
        await WaitForReadyAsync();
        string id = _runs.Run.RunId;
        await HitAsync();
        _runs.Leave();
        _save.Recovery = abandon ? "recoverable" : "exhausted";
        var animation = new UniTaskCompletionSource();
        if (interrupt)
        {
            _flow.PlayGameOver = () =>
            {
                _over++;
                return animation.Task;
            };
        }
        await _runs.ResumeAsync();
        using (_status.LockInput())
        {
            if (!abandon)
            {
                _end.Keep(id, _save.Report("game_over", "result"));
            }
            await UniTask.DelayFrame(3);
            Assert.Zero(_over);
            Assert.IsTrue(_runs.IsPlaying);
        }
        await UniTask.DelayFrame(4);
        if (abandon)
        {
            Assert.IsTrue(await _flow.AbandonAsync(new PlayTimeDto()));
            Assert.IsFalse(await _flow.AbandonAsync(new PlayTimeDto()));
        }
        Assert.AreEqual(abandon ? 0 : 1, _over);
        if (interrupt)
        {
            Assert.IsTrue(_runs.IsPlaying);
            Assert.IsNull(_results.Current);
            _runs.Leave();
        }
        Assert.AreEqual(2, _left);
        Assert.IsTrue(_results.Current.CanChoose);
        if (interrupt)
        {
            // 같은 실행의 타이틀에서 다시 조회한다. 이전 연출의 완료는 새 회차에도 도착할 수 있다.
            _choices.RestoreCheck(await _runs.CheckAsync());
        }
        if (abandon)
        {
            var ending = await RestartAsync(id);
            Assert.IsNull(ending.Playback());
            Assert.Zero(_over);
        }
        await RetryAsync(id, abandon ? "abandoned" : "game_over");
        if (interrupt)
        {
            animation.TrySetResult();
            await UniTask.DelayFrame(1);
            Assert.AreEqual(1, _over);
            Assert.AreEqual(2, _left);
            Assert.IsNull(_results.Current);
            AssertReady();
        }
    });

    private async UniTask RetryAsync(string id, string reason)
    {
        Assert.IsFalse(_runs.IsPlaying);
        Assert.AreEqual(reason, _results.Current.Report.Status);
        Assert.IsTrue(_results.Current.CanChoose);
        Assert.IsTrue(await _choices.ChooseAsync(id, true));
        Assert.IsFalse(await _choices.ChooseAsync(id, true));
        await WaitForReadyAsync();
        Assert.AreEqual(2, _save.Starts);
        Assert.AreNotEqual(id, _runs.Run.RunId);
        Assert.IsNull(_results.Current);
        Assert.AreEqual(0, _equipment.Active.CurrentLevel);
        Assert.IsFalse(_shop.Snapshot.Slots[0].IsPurchased);
        Assert.IsEmpty(_relics.GetEquippedIds());
        Assert.AreEqual(5, _storage.Slots.EmptyCount);
        Assert.Zero(_currency.Balance.Ether);
        Assert.AreEqual(1, _state.ForgeStage);
        AssertReady();
        await HitAsync();
        Assert.AreEqual(1, _equipment.Active.CurrentLevel);
    }

    private async UniTask WaitForReadyAsync()
    {
        // 회차를 떠나기 전에 복원 직후의 회생 판정까지 소비한다. 이전 관리자의 입력 대기를 남기지 않는다.
        await UniTask.DelayFrame(4);
        Assert.IsTrue(_flow.Recovery.IsReady);
    }

    private void AssertReady()
    {
        Assert.IsTrue(_runs.IsPlaying);
        Assert.IsFalse(_status.IsInputLocked);
        Assert.IsFalse(_buffs.IsTimerPaused);
        Assert.AreEqual(EnhanceBlock.None, _enhance.Judge(false));
    }

    private static UniTask Ignore(EnhancePresentationPlan plan) => UniTask.CompletedTask;

    private async UniTask HitAsync()
    {
        AssertReady();
        Assert.IsTrue((await _enhance.EnhanceAsync(null, Ignore, Ignore)).Success);
    }

    private async UniTask SellAsync()
    {
        // SellRepository가 비가상이라 공개 메서드가 호출하는 같은 처리기에 전송 함수만 주입한다.
        var method = typeof(SellManager).GetMethod("RunAsync", BindingFlags.NonPublic | BindingFlags.Instance);
        Func<UniTask<RpcResponseDto<SellResponseDto>>> send = _save.SellAsync;
        Func<SalePreview, UniTask<bool>> confirm = _ => UniTask.FromResult(true);
        Func<SaleSummary, UniTask> play = _ => UniTask.CompletedTask;
        object[] args = { new[] { _equipment.Active }, send, confirm, play };
        var response = await (UniTask<RpcResponseDto<SellResponseDto>>)method.Invoke(_sell, args);
        Assert.AreEqual(response.Result.NewEquipmentId, _equipment.Active.InstanceId);
    }

    private static MasterDataManager Master()
    {
        var master = EquipmentTestData.CreateMasterData();
        string[] keys = { EquipmentConfigDto.ContentId, EquipmentGradeDto.ContentId, EquipmentDefinitionDto.ContentId };
        var rows = keys.SelectMany(key => master.Rules.GetAll(EquipmentConfigDto.SystemType, key)).ToList();
        void Add<T>(string system, string key, T value, int level = 0)
        {
            rows.Add(new BalanceRuleDto
            {
                SystemType = system,
                ContentId = key,
                RuleLevel = level,
                RuleData = JsonSerializer.SerializeToElement(value)
            });
        }
        Add("shop", "shop_config", new ShopConfigDto { SlotCount = 3 });
        Add("equipment", "storage_config", new StorageConfigDto { SlotCount = 5 });
        Add("relic", "relic_config", new RelicConfigDto { SlotCount = 5 });
        Add("relic", "relic_effects", new RelicEffectDto());
        Add(SellConfigDto.SystemType, SellConfigDto.ContentId, new SellConfigDto
        {
            ConfirmLevel = 15,
            SpecialConfirmLevel = 50,
            MaxSellLevel = 99,
            MaxSaleMultiplier = 2
        });
        Add(SellConfigDto.SystemType, SellPriceDto.ContentId, new SellPriceDto { Level = 1, BaseSellPrice = 10 }, 1);
        Add(EnhanceConfigDto.SystemType, EnhanceConfigDto.ContentId, new EnhanceConfigDto { InputCooldown = 0.2f });
        Add(EnhanceConfigDto.SystemType, EnhanceComboTierDto.ContentId, new EnhanceComboTierDto());
        typeof(MasterDataManager).GetProperty(nameof(MasterDataManager.Rules)).SetValue(master, new BalanceRuleSet("test", rows));
        return master;
    }

    private enum FinalOutcome { Clear, Defense, Destruction, Interrupted }

    private sealed class Save
    {
        public readonly List<string> Phases = new();
        public readonly List<Guid> Attempts = new();
        public int Starts;
        public Guid Sword;
        public int Level;
        public int Highest;
        public FinalOutcome Final;
        public Guid? InheritanceOwner;
        public EquipmentInstanceDto[] Storage;
        public int Ether;
        public bool Bought;
        public bool SpecialAward;
        public CodexStateDto Codex;
        public int FreeRefresh;
        public int ShopVersion;
        public long Version = 1;
        public double Clock;
        public string Recovery;
        public bool LoseAbandonReply;
        public UniTaskCompletionSource<RpcResponseDto<RunEntryDto>> PendingConfirmation;
        public bool CompleteCodexOnClear = true;
        public bool LoseResultReply;
        public int Abandons;
        public bool Confirmed;
        public RunResultDto Result;
        public string Id => $"run-{Starts}";

        public void Start()
        {
            Starts++;
            Sword = Guid.NewGuid();
            Level = Ether = 0;
            Highest = 0;
            Final = FinalOutcome.Clear;
            InheritanceOwner = null;
            Storage = new EquipmentInstanceDto[5];
            Bought = SpecialAward = false;
            ShopVersion = 1;
            FreeRefresh = Codex?.Growth.FreeRefreshMax ?? 0;
            Recovery = "ready";
            Confirmed = LoseAbandonReply = false;
            Result = null;
        }

        public RunResultDto Report(string status, string phase)
        {
            Result = JsonSerializer.Deserialize<RunResultDto>(@"{""statistics"":{},""initial_growth"":{},
                ""final_state"":{""statistics"":{},""codex_growth"":{""target"":55,""registered"":10}}}");
            Result.RunId = Id;
            Result.Status = status;
            if (status == "cleared" && CompleteCodexOnClear)
            {
                Result.FinalState.CodexGrowth.Registered = 55;
                Result.FinalState.CodexGrowth.IsComplete = true;
            }
            Result.EndingPhase = phase;
            return Result;
        }

        private UserRelicDto[] Relics()
        {
            if (Final is FinalOutcome.Clear or FinalOutcome.Interrupted)
            {
                return Bought ? new[] { new UserRelicDto { RelicId = "R01", PurchasePrice = 1 } } : Array.Empty<UserRelicDto>();
            }
            var items = new List<UserRelicDto>();
            if (Final == FinalOutcome.Defense)
            {
                items.Add(new UserRelicDto { RelicId = "R11", SlotIndex = 0, ConsumedUses = 4, MaxUses = 5 });
            }
            items.AddRange(new[] { "R08", "R14", "R17" }
                .Select((id, index) => new UserRelicDto { RelicId = id, SlotIndex = index + 1 }));
            return items.ToArray();
        }

        public UniTask<RpcResponseDto<T>> Reply<T>(T result)
        {
            var shop = new ShopStateDto
            {
                ShopVersion = this.ShopVersion,
                FreeRefreshRemaining = FreeRefresh,
                FreeRefreshGrantedMax = Codex?.Growth.FreeRefreshMax ?? 0,
                Slots = Enumerable.Range(0, 3).Select(i => new ShopSlotDto
                {
                    SlotIndex = i,
                    RelicId = $"R0{i + 1}",
                    IsPurchased = Bought && i == 0
                }).ToArray()
            };
            var state = new
            {
                codex = Codex,
                storage = Storage,
                relics = Relics(),
                synergy_records = Array.Empty<object>(),
                synergy = new
                {
                    pending = InheritanceOwner.HasValue ? new[]
                    {
                        new PendingEffectDto
                        {
                            EffectId = "SB04", SourceSynergyId = "S05",
                            EquipmentInstanceId = InheritanceOwner.ToString(), RemainingUses = 1
                        }
                    } : Array.Empty<PendingEffectDto>()
                },
                active_equipment = new { instance_id = Sword, current_level = Level },
                buffs = InheritanceOwner.HasValue ? new[]
                {
                    new BuffStateDto
                    {
                        SourceType = "synergy", SourceId = "SB04", EquipmentInstanceId = InheritanceOwner,
                        RemainingUses = 1, IsApplicable = true
                    }
                } : Array.Empty<BuffStateDto>(),
                run = new { highest_level = Highest, forge_stage = 1 + new[] { 5, 15, 30, 50, 75, 99, 100 }.Count(x => Highest >= x) },
                flow = new { status = Recovery },
                enhance = new
                {
                    combo = 0,
                    target_level = 99,
                    paused_equipment_id = Level == 99 ? Sword : (Guid?)null,
                    preview = new { cost = Level == 99 ? 0 : 10, is_affordable = true, is_free = Level == 99, probabilities = new { }, steps = Array.Empty<object>() }
                },
                currency = new CurrencySnapshotDto
                {
                    Gold = 10000,
                    Ether = Ether,
                    RunStats = new CurrencyRunStatsDto(),
                    LifetimeStats = new CurrencyLifetimeStatsDto()
                },
                shop
            };
            return UniTask.FromResult(new RpcResponseDto<T>
            {
                Success = true,
                SaveVersion = Version,
                Result = result,
                StateChanges = JsonSerializer.SerializeToElement(state),
                RunResult = Confirmed ? null : Result
            });
        }

        public UniTask<RpcResponseDto<SellResponseDto>> SellAsync()
        {
            Sword = Guid.NewGuid();
            Level = 0;
            Ether = 3;
            return Reply(new SellResponseDto { TotalEther = 3, NewEquipmentId = Sword });
        }
    }

    private sealed class Runs : RunRepository
    {
        private readonly Save _save;
        public Runs(Save save) : base(null) => _save = save;

        public override UniTask<RpcResponseDto<RunEntryDto>> StartAsync(string executionId, RunVersion replaced)
        {
            if (replaced != null && replaced.SaveVersion != _save.Version)
            {
                Assert.AreEqual(_save.Id, replaced.RunId);
                return UniTask.FromResult(new RpcResponseDto<RunEntryDto>
                {
                    Success = false,
                    ErrorCode = RpcErrorCode.VersionConflict
                });
            }
            _save.Start();
            return Entry();
        }

        public override UniTask<RpcResponseDto<RunEntryDto>> LoadAsync(string mode, string executionId) =>
            _save.Starts == 0 ? _save.Reply(new RunEntryDto()) : Entry();

        private UniTask<RpcResponseDto<RunEntryDto>> Entry() => _save.Reply(new RunEntryDto
        {
            Run = new RunSummaryDto
            {
                RunId = _save.Id,
                Status = _save.Result?.Status ?? "in_progress",
                BalanceVersionId = "test"
            },
            // load_game은 본편 시작 전 종료한 회차의 결과를 다시 열지 않는다.
            RunResult = _save.Confirmed || _save.Result?.EndingPhase == "birth" ? null : _save.Result
        });
    }

    private sealed class Forge : EnhanceRepository
    {
        private readonly Save _save;
        public Forge(Save save) : base(null) => _save = save;

        public override UniTask<RpcResponseDto<EnhanceResultDto>> EnhanceAsync(
            Guid equipmentId, BuffTimerSampleDto timer, PlayTimeDto time) => Hit(equipmentId, null);

        public override UniTask<RpcResponseDto<EnhanceResultDto>> EnhanceFinalAsync(
            Guid equipmentId, Guid attemptId, BuffTimerSampleDto timer, PlayTimeDto time) => Hit(equipmentId, attemptId);

        private UniTask<RpcResponseDto<EnhanceResultDto>> Hit(Guid equipmentId, Guid? attempt)
        {
            Assert.AreEqual(_save.Sword, equipmentId);
            Assert.AreEqual(_save.Level == 99, attempt.HasValue);
            if (attempt.HasValue)
            {
                _save.Attempts.Add(attempt.Value);
                if (_save.Final == FinalOutcome.Interrupted)
                {
                    throw new RequestAbandonedException(new TimeoutException());
                }
            }
            _save.Clock += 250;
            if (attempt.HasValue && _save.Final != FinalOutcome.Clear)
            {
                return FailedFinal(equipmentId, attempt.Value);
            }
            int before = _save.Level;
            bool inherited = _save.InheritanceOwner == equipmentId;
            _save.InheritanceOwner = null;
            _save.Level += inherited ? 2 : 1;
            _save.Highest = Math.Max(_save.Highest, _save.Level);
            if (attempt.HasValue)
            {
                _save.Report("cleared", "birth");
            }
            return _save.Reply(new EnhanceResultDto
            {
                EquipmentId = equipmentId,
                AttemptId = attempt,
                IsFinal = attempt.HasValue,
                IsCleared = attempt.HasValue,
                LevelBefore = before,
                LevelAfter = _save.Level,
                InitialResult = inherited ? "great_success" : "success",
                FinalResult = inherited ? "great_success" : "success",
                Evolution = new EnhanceEvolutionDto { FirstReachedIndices = Array.Empty<int>() },
                Special = new EnhanceSpecialDto { Boundaries = Array.Empty<int>() }
            });
        }

        private UniTask<RpcResponseDto<EnhanceResultDto>> FailedFinal(Guid equipmentId, Guid attempt)
        {
            bool broken = _save.Final == FinalOutcome.Destruction;
            if (broken)
            {
                _save.Sword = Guid.NewGuid();
                _save.Level = 49;
                _save.InheritanceOwner = _save.Sword;
            }
            else
            {
                // 마지막 방어를 소모한 저장에는 R11이 없고 다음 파괴는 그대로 확정된다.
                _save.Final = FinalOutcome.Destruction;
            }
            // 파괴 응답의 level_after는 원래 검의 단계다. 계승 검은 장비 스냅샷으로 전달한다.
            return _save.Reply(new EnhanceResultDto
            {
                EquipmentId = equipmentId,
                AttemptId = attempt,
                IsFinal = true,
                IsFree = true,
                LevelBefore = 99,
                LevelAfter = 99,
                InitialResult = "destroy",
                FinalResult = broken ? "destroy" : "protected",
                Protection = broken ? null : new EnhanceProtectionDto { Type = "full", SourceId = "R11", RelicId = "R11", SlotIndex = 0 },
                IsDestroyed = broken,
                NewEquipmentId = broken ? _save.Sword : (Guid?)null,
                InheritedLevel = broken ? 49 : (int?)null,
                BuffEvents = broken && _save.SpecialAward
                    ? new[] { new BuffEventDto { Type = "acquire", BuffId = "B01", Level = 1 } }
                    : Array.Empty<BuffEventDto>(),
                Evolution = new EnhanceEvolutionDto { FirstReachedIndices = Array.Empty<int>() },
                Special = new EnhanceSpecialDto { Boundaries = Array.Empty<int>() }
            });
        }
    }

    private sealed class Exchange : StorageRepository
    {
        private readonly Save _save;
        public Exchange(Save save) : base(null) => _save = save;

        public override UniTask<RpcResponseDto<StorageResponseDto>> StoreAsync(Guid active, int slot, Guid? sell)
        {
            Assert.AreEqual(_save.Sword, active);
            Assert.IsNull(sell);
            Assert.IsNull(_save.Storage[slot]);
            return Replace(slot, new EquipmentInstanceDto { InstanceId = Guid.NewGuid() }, "store");
        }

        public override UniTask<RpcResponseDto<StorageResponseDto>> SwapAsync(Guid target, int slot)
        {
            Assert.AreEqual(_save.Storage[slot].InstanceId, target);
            return Replace(slot, _save.Storage[slot], "swap");
        }

        private UniTask<RpcResponseDto<StorageResponseDto>> Replace(int slot, EquipmentInstanceDto next, string action)
        {
            var stored = new EquipmentInstanceDto
            {
                InstanceId = _save.Sword,
                CurrentLevel = _save.Level,
                SlotIndex = slot,
                StoredOrder = action == "store" ? 0 : 1
            };
            _save.Storage[slot] = stored;
            _save.Sword = next.InstanceId;
            _save.Level = next.CurrentLevel;
            return _save.Reply(new StorageResponseDto
            {
                Action = action,
                SlotIndex = slot,
                StoredEquipmentId = stored.InstanceId,
                NewEquipmentId = next.InstanceId,
                IsComboReset = true
            });
        }
    }

    private sealed class Store : ShopRepository
    {
        private readonly Save _save;
        public Store(Save save) : base(null) => _save = save;

        public override UniTask<RpcResponseDto<ShopResponseDto>> RefreshAsync(long version)
        {
            Assert.AreEqual(1, version);
            Assert.AreEqual(1, _save.FreeRefresh);
            _save.FreeRefresh--;
            _save.ShopVersion++;
            return _save.Reply(new ShopResponseDto());
        }

        public override UniTask<RpcResponseDto<ShopResponseDto>> PurchaseAsync(long version, ShopSlotDto slot, int? replace)
        {
            Assert.AreEqual(1, version);
            Assert.AreEqual(3, _save.Ether);
            _save.Bought = true;
            _save.ShopVersion++;
            _save.Ether = 2;
            return _save.Reply(new ShopResponseDto { RelicId = slot.RelicId, Price = 1, EtherDelta = -1 });
        }
    }

    private sealed class Flow : GameFlowRepository
    {
        private readonly Save _save;
        public Flow(Save save) : base(null) => _save = save;

        public override UniTask<RpcResponseDto<RunEntryDto>> AbandonAsync(PlayTimeDto playTime)
        {
            _save.Abandons++;
            var report = _save.Report("abandoned", "result");
            if (_save.LoseAbandonReply)
            {
                throw new RequestAbandonedException(new TimeoutException());
            }
            return _save.Reply(new RunEntryDto { RunResult = report });
        }

        public override UniTask<RpcResponseDto<RunEntryDto>> ConfirmResultAsync(string runId)
        {
            Assert.AreEqual(_save.Result.RunId, runId);
            Assert.AreEqual("result", _save.Result.EndingPhase);
            if (_save.PendingConfirmation != null)
            {
                var pending = _save.PendingConfirmation;
                _save.PendingConfirmation = null;
                return pending.Task;
            }
            _save.Confirmed = true;
            return _save.Reply(new RunEntryDto
            {
                Run = new RunSummaryDto { RunId = runId, Status = _save.Result.Status, BalanceVersionId = "test" }
            });
        }
    }

    private sealed class Progress : EndingProgressRepository
    {
        private readonly Save _save;
        public Progress(Save save) : base(null) => _save = save;

        public override UniTask<RpcResponseDto<EndingProgressDto>> SaveAsync(string runId, string phase)
        {
            Assert.AreEqual(_save.Id, runId);
            _save.Phases.Add(phase);
            var report = _save.Report("cleared", phase);
            if (phase == "result" && _save.LoseResultReply)
            {
                _save.LoseResultReply = false;
                throw new RequestAbandonedException(new TimeoutException());
            }
            return _save.Reply(new EndingProgressDto { Report = report });
        }
    }
}
