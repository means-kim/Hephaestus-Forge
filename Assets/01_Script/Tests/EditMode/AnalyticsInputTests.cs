using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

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
    private SellManager _sellManager;
    private RecordScreenUseCase _screen;
    private FlushAnalyticsUseCase _flush;
    private RecordTutorialUseCase _tutorialRecord;
    private TutorialManager _tutorial;
    private PauseRunManager _pause;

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
        _sellManager = new SellManager(null, masterData, _status, currency, equipments, relics, buffs, shop, runState);
        var requests = new GameRequestManager(null, null, null, new RunVersion());
        _enhanceRepository = new FakeEnhanceRepository();
        _enhanceManager = new EnhanceManager(
            _enhanceRepository, masterData, requests, _status, currency, equipments, buffs, _sellManager, runState, () => _nowMs);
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
        _tutorial = new TutorialManager(buffs);
        _shortcut = new RecordShortcutUseCase(_events, _runManager, _status, _sellManager, _tutorial);
        _tutorialRecord = new RecordTutorialUseCase(_events, _consent, () => _nowMs);
        var playTime = new PlayTimeManager(new FakePlayStateRepository(), _runManager, buffs, _status, new PausableClock(() => _nowMs));
        _pause = new PauseRunManager(_runManager, _status, playTime, () => false);
        _ = new RecordPauseUseCase(_events, _consent, _runManager, _pause, () => _nowMs);
        _screen = new RecordScreenUseCase(_events, _consent, () => _nowMs);
        _flush = new FlushAnalyticsUseCase(_events);
        SignIn("accepted");
        _runManager.StartAsync().GetAwaiter().GetResult();
        SetPreview(true);
    }

    [Test]
    public void 거절_중에_시작한_입력과_탭_이탈_시간을_참여_뒤에_남기지_않는다()
    {
        SignIn("declined");
        _enhanceInput.Execute(false);
        _finalCharge.Start();
        _flush.SetAway(true, 0);
        SignIn("accepted");
        _nowMs = 2000;
        _flush.SetAway(false, _nowMs);
        _finalCharge.Cancel();
        _enhanceInput.Execute(true);
        Assert.That(Flush(), Is.EqualTo(new[] { "keyboard_enhance {}" }));
    }

    [Test]
    public void 재참여_직전의_대기_입력은_같은_프레임의_새_입력에_섞이지_않는다()
    {
        _enhanceInput.Press(false);
        SignIn("declined");
        _enhanceInput.Press(true);
        SignIn("accepted");
        _enhanceInput.Press(false);
        _enhanceInput.ProcessPending(() => false);
        _enhanceInput.ProcessPending(() => false);
        Assert.That(Flush(), Is.EqualTo(new[] { "mouse_enhance {}" }));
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
        _nowMs = 300;
        _finalCharge.Start();
        _nowMs = 700;
        _finalCharge.Cancel();
        _finalCharge.Cancel();
        Assert.That(Flush(), Is.EqualTo(new[] { "final_charge_start {}", @"final_charge_cancel {""duration_ms"":700}" }));
    }

    [Test]
    public void 최종_강화_버튼이_무시한_입력은_홀드를_시작하거나_취소하지_않는다()
    {
        var root = new GameObject();
        try
        {
            var button = root.AddComponent<HoldButtonView>();
            var recorder = root.AddComponent<AnalyticsHoldRecorder>();
            recorder.Initialize(_finalCharge, button);
            // EditMode 어셈블리에서 uGUI 입력 형식은 HoldButtonViewTests와 같이 읽는다.
            Type pointer = typeof(HoldButtonView).GetMethod("OnPointerDown").GetParameters()[0].ParameterType;
            PropertyInfo key = pointer.GetProperty("button");
            void Press(string method, string name)
            {
                object input = Activator.CreateInstance(pointer, new object[] { null });
                key.SetValue(input, Enum.Parse(key.PropertyType, name));
                typeof(HoldButtonView).GetMethod(method).Invoke(button, new[] { input });
            }

            void Notify(string method, bool value)
            {
                typeof(HoldButtonView).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic)
                    .Invoke(button, new object[] { value });
            }

            Press("OnPointerDown", "Right");
            Press("OnPointerUp", "Right");
            Notify("OnApplicationFocus", false);
            Press("OnPointerDown", "Left");
            Notify("OnApplicationPause", true);
            Notify("OnApplicationFocus", true);
            Press("OnPointerDown", "Left");
            Assert.That(_events.WaitingCount, Is.Zero);
            Notify("OnApplicationPause", false);
            Press("OnPointerDown", "Left");
            _nowMs = 300;
            Press("OnPointerUp", "Right");
            _nowMs = 700;
            Press("OnPointerUp", "Left");
            Press("OnPointerExit", "Left");
            Assert.That(Flush(), Is.EqualTo(new[] { "final_charge_start {}", @"final_charge_cancel {""duration_ms"":700}" }));
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    [TestCase("release")]
    [TestCase("deselect")]
    [TestCase("cancel")]
    [TestCase("complete")]
    public void 키보드_홀드_중_포인터가_겹쳐도_버튼이_확정한_시작과_취소만_남긴다(string outcome)
    {
        var root = new GameObject("FinalHold", typeof(RectTransform));
        try
        {
            var button = root.AddComponent<HoldButtonView>();
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            FieldInfo fill = typeof(HoldButtonView).GetField("_fill", flags);
            fill.SetValue(button, root.AddComponent(fill.FieldType));
            var recorder = root.AddComponent<AnalyticsHoldRecorder>();
            recorder.Initialize(_finalCharge, button);
            MethodInfo read = typeof(HoldButtonView).GetMethod("ReadSpace", flags);
            void Space(bool selected, bool held, bool pressed) =>
                read.Invoke(button, new object[] { selected, held, pressed });

            Space(false, false, false);
            Space(true, true, true);
            _nowMs = 300;
            Type pointer = typeof(HoldButtonView).GetMethod("OnPointerDown").GetParameters()[0].ParameterType;
            object input = Activator.CreateInstance(pointer, new object[] { null });
            foreach (string method in new[] { "OnPointerDown", "OnPointerUp", "OnPointerExit" })
            {
                typeof(HoldButtonView).GetMethod(method).Invoke(button, new[] { input });
            }

            _nowMs = outcome == "complete" ? 1500 : 700;
            if (outcome == "complete")
            {
                typeof(HoldButtonView).GetMethod("Advance", flags).Invoke(button, new object[] { 1.5f });
            }
            else if (outcome == "deselect")
            {
                Space(false, true, false);
            }
            else if (outcome == "cancel")
            {
                button.CancelHold();
            }
            Space(true, false, false);
            button.CancelHold();
            Assert.That(Flush(), Is.EqualTo(outcome == "complete"
                ? new[] { "final_charge_start {}" }
                : new[] { "final_charge_start {}", @"final_charge_cancel {""duration_ms"":700}" }));
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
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
    public void 유물_관리_단축키는_판매와_별도로_누른_순간의_허용_상태를_따른다()
    {
        bool canToggle = false;
        var shortcut = new RecordShortcutUseCase(_events, _runManager, _status, _sellManager, _tutorial, () => canToggle);
        Assert.That(_sellManager.CanSell, Is.True);
        shortcut.Execute("relic");
        shortcut.Execute("sell");
        canToggle = true;
        shortcut.Execute("relic");
        canToggle = false;
        _status.Begin();
        shortcut.Execute("relic");
        _status.End();
        _tutorial.Load(new TutorialHistoryDto());
        shortcut.Execute("relic");
        Assert.That(Flush(), Is.EqualTo(new[]
        {
            @"input_blocked:relic {""reason"":""unavailable""}", "shortcut_used:sell {}", "shortcut_used:relic {}",
            @"input_blocked:relic {""reason"":""requesting""}", @"tutorial_invalid_input:T01 {""reason"":""relic""}"
        }));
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

    [Test]
    public void 안내를_보여_준_것과_끝낼_때까지_걸린_시간을_한_번씩_남긴다()
    {
        _tutorialRecord.Show("T01");
        _nowMs = 900;
        _tutorialRecord.Show("T01");
        _tutorialRecord.Complete("T01");
        _tutorialRecord.Complete("T01");
        _tutorialRecord.Show("T02");
        _tutorialRecord.Skip();
        _tutorialRecord.Show(null);
        Assert.That(Flush(), Is.EqualTo(new[]
        {
            "tutorial_start {}", "tutorial_step_shown:T01 {}", @"tutorial_step_completed:T01 {""duration_ms"":900}",
            "tutorial_step_shown:T02 {}", "tutorial_skip:T02 {}"
        }));
    }

    [Test]
    public void 참여하기_전에_나온_안내와_일시정지는_끝낼_때도_남기지_않는다()
    {
        SignIn("declined");
        _tutorialRecord.Show("T02");
        _pause.Pause();
        SignIn("accepted");
        _tutorialRecord.Show("T02");
        _tutorialRecord.Complete("T02");
        _pause.Continue();
        Assert.That(_pause.State, Is.EqualTo(PauseState.Playing));
        Assert.That(Flush(), Is.Empty);
    }

    [Test]
    public void 첫_강화_안내_중에_누른_단축키는_튜토리얼의_잘못된_입력이다()
    {
        _tutorial.Load(new TutorialHistoryDto());
        _shortcut.Execute("sell");
        _tutorial.FirstConfirmed();
        _shortcut.Execute("sell");
        Assert.That(Flush(), Is.EqualTo(new[] { @"tutorial_invalid_input:T01 {""reason"":""sell""}", "shortcut_used:sell {}" }));
    }

    [Test]
    public void 직접_멈춘_것과_탭을_떠나_멈춘_것을_나누고_멈춘_시간을_남긴다()
    {
        _pause.Pause();
        _nowMs = 2500;
        _pause.Continue();
        _pause.SetAway(true);
        _nowMs = 4000;
        _pause.SetAway(false);
        _pause.Continue();
        Assert.That(Flush(), Is.EqualTo(new[]
        {
            @"pause {""reason"":""manual""}", @"resume {""duration_ms"":2500}",
            @"pause {""reason"":""inactive""}", @"resume {""duration_ms"":1500}"
        }));
    }

    [Test]
    public void 멈춘_채_타이틀로_나가면_이어서_한_것으로_남기지_않는다()
    {
        _pause.Pause();
        _pause.SaveAndLeaveAsync().GetAwaiter().GetResult();
        Assert.That(_runManager.IsPlaying, Is.False);
        Assert.That(Flush(), Is.EqualTo(new[] { @"pause {""reason"":""manual""}" }));
    }

    [Test]
    public void 안내_화면과_같은_단계를_따라가고_회차에서_나오면_비운다()
    {
        GameObject instance = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/02_Prefab/GameFlow/Tutorial.prefab"));
        try
        {
            var view = instance.GetComponentInChildren<TutorialView>(true);
            var binder = BindTutorial(instance, view, () => string.Empty);

            _tutorial.Load(new TutorialHistoryDto());
            Call(binder, "Update");
            _tutorial.Observe(TutorialTrigger.Growth, 5);
            _tutorial.FirstConfirmed();
            Call(binder, "Update");
            Call(view, "Next");
            Call(binder, "Update");
            view.SkipAll();
            Call(binder, "Update");
            Assert.That(Flush().Select(text => text.Split(' ')[0]), Is.EqualTo(new[]
            {
                "tutorial_start", "tutorial_step_shown:T01", "tutorial_step_completed:T01", "tutorial_step_shown:T02",
                "tutorial_step_completed:T02", "tutorial_step_shown:T03", "tutorial_skip:T03"
            }));

            _analyticsRepository.Sent.Clear();
            _tutorial.Leave();
            _tutorial.Load(new TutorialHistoryDto());
            _tutorial.Leave();
            _runManager.Leave();
            Call(binder, "Update");
            Assert.That(Flush(), Is.Empty);
        }
        finally
        {
            Object.DestroyImmediate(instance);
        }
    }

    [Test]
    public void 숨겨진_최종_안내는_파괴_안내에_영향을_주지_않고_실제로_보일_때만_기록한다()
    {
        GameObject instance = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/02_Prefab/GameFlow/Tutorial.prefab"));
        try
        {
            var view = instance.GetComponentInChildren<TutorialView>(true);
            string rates = string.Empty;
            var binder = BindTutorial(instance, view, () => rates);
            _tutorial.Load(new TutorialHistoryDto { FirstCompleted = true, Pending = new[] { "T14" } });
            Call(binder, "Update");
            _tutorial.Observe(TutorialTrigger.Destruction, 0);
            Call(binder, "Update");
            Call(view, "Next");
            Call(binder, "Update");
            Assert.That(Flush().Select(text => text.Split(' ')[0]), Is.EqualTo(new[]
            {
                "tutorial_step_shown:T11", "tutorial_step_completed:T11"
            }));

            _analyticsRepository.Sent.Clear();
            rates = "성공 7%";
            view.Refresh();
            Call(binder, "Update");
            Call(binder, "Update");
            Call(view, "Next");
            Call(binder, "Update");
            Assert.That(Flush().Select(text => text.Split(' ')[0]), Is.EqualTo(new[]
            {
                "tutorial_step_shown:T14", "tutorial_step_completed:T14"
            }));
        }
        finally
        {
            Object.DestroyImmediate(instance);
        }
    }

    [Test]
    public void 참여_전에_열린_도움말은_다시_열어야_기록하고_일시정지_중에는_세지_않는다()
    {
        GameObject instance = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/02_Prefab/GameFlow/Tutorial.prefab"));
        try
        {
            SignIn("declined");
            var view = instance.GetComponentInChildren<TutorialView>(true);
            var binder = BindTutorial(instance, view, () => string.Empty);
            _tutorial.Load(new TutorialHistoryDto { FirstCompleted = true, Pending = new[] { "T11" } });
            Call(binder, "Update");
            view.ShowHelp("T02");
            Assert.That(_events.WaitingCount, Is.Zero);

            SignIn("accepted");
            Call(binder, "Update");
            view.ShowHelp("T02");
            Assert.That(view.TryDismissHelp(), Is.True);
            view.ShowHelp("T11");
            view.ShowHelp("T02");
            view.ShowHelp("T02");
            Call(binder, "Update");
            Assert.That(view.TryDismissHelp(), Is.True);
            _pause.Pause();
            view.ShowHelp("T02");
            _pause.SetAway(true);
            _pause.SetAway(false);
            _nowMs = 700;
            _pause.Continue();
            Call(binder, "Update");
            view.ShowHelp("T02");
            Assert.That(Flush(), Is.EqualTo(new[]
            {
                "tutorial_help_open {}", @"pause {""reason"":""manual""}", @"resume {""duration_ms"":700}", "tutorial_help_open {}"
            }));
        }
        finally
        {
            Object.DestroyImmediate(instance);
        }
    }

    private AnalyticsTutorialBinder BindTutorial(GameObject instance, TutorialView view, Func<string> finalRates)
    {
        var actions = new TutorialUseCase(_tutorial, _status);
        view.Initialize(_status, _ => null, finalRates);
        actions.Bind(view.LoadHistory, view.Enqueue, view.FirstSucceeded);
        view.Completed += actions.Complete;
        _runManager.Left += () => Call(view, "ResetHistory");
        var binder = instance.AddComponent<AnalyticsTutorialBinder>();
        binder.Initialize(_tutorialRecord, actions, view, new LeaveRunUseCase(_runManager));
        return binder;
    }

    [Test]
    public void 엔딩의_장면과_결과_화면이_열려_있던_시간을_남긴다()
    {
        GameObject instance = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/02_Prefab/GameFlow/Ending.prefab"));
        var other = new GameObject();
        try
        {
            var view = instance.GetComponent<EndingView>();
            var results = new RunResultManager();
            var binder = other.AddComponent<AnalyticsScreenBinder>();
            typeof(AnalyticsScreenBinder).GetField("_recordScreenUseCase", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(binder, _screen);
            binder.AddEnding(view, other.AddComponent<RunResultView>(), new GetRunResultUseCase(results));

            view.Play(new RequestStatusManager(), EndingSequence.Phase.Story, 1, 0, "1분", "100", "장비", true, "", "");
            Call(binder, "Update");
            _nowMs = 20000;
            Call(view, "OnDisable");
            view.enabled = false;
            Call(binder, "Update");
            results.Restore(CreateResult("credits"));
            view.enabled = true;
            view.Play(_status, EndingSequence.Phase.Credits, 1, 0, "1분", "100", "장비", true, "", "");
            Call(binder, "Update");
            _nowMs = 25000;
            view.Stop();
            Call(binder, "Update");
            _nowMs = 28000;
            view.Play(_status, EndingSequence.Phase.Credits, 1, 0, "1분", "100", "장비", true, "", "");
            Call(binder, "Update");
            Call(binder, "Update");
            _nowMs = 48000;
            view.Stop();
            results.Restore(CreateResult("result"));
            Call(binder, "Update");
            _nowMs = 51000;
            results.Acknowledge("one");
            Call(binder, "Update");
            Assert.That(Flush(), Is.EqualTo(new[]
            {
                "screen_open:ending_story {}", @"screen_close:ending_story {""duration_ms"":20000}",
                "screen_open:ending_credits {}", @"screen_close:ending_credits {""duration_ms"":5000}",
                "screen_open:ending_credits {}", @"screen_close:ending_credits {""duration_ms"":20000}",
                "screen_open:run_result {}", @"screen_close:run_result {""duration_ms"":3000}"
            }));
        }
        finally
        {
            Object.DestroyImmediate(instance);
            Object.DestroyImmediate(other);
        }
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
        _tutorialRecord.Show("T01");
        _tutorialRecord.Complete("T01");
        _tutorialRecord.Skip();
        _pause.Pause();
        _pause.Continue();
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
        Assert.That(prefab.GetComponent<AnalyticsTutorialBinder>(), Is.Not.Null);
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

    // 편집 모드에서는 유니티가 부르지 않는 함수를 직접 부른다.
    private static void Call(object target, string method)
    {
        target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, null);
    }

    private static RunResultDto CreateResult(string phase)
    {
        return Parse($@"{{""run_id"":""one"",""status"":""cleared"",""ending_phase"":""{phase}"",""elapsed_ms"":1,""statistics"":{{}},
            ""initial_growth"":{{}},""final_state"":{{""codex_growth"":{{}}}}}}").Deserialize<RunResultDto>();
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

    private class FakePlayStateRepository : PlayStateRepository
    {
        public FakePlayStateRepository() : base(null)
        {
        }

        public override UniTask<bool> SaveAsync(PlayStateDto state)
        {
            return UniTask.FromResult(true);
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
