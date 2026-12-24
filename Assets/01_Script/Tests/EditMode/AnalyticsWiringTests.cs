using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

// ANA-14, 15: 실제 GameScene을 GameInstaller로 묶은 뒤 행동마다 한 번만 남기는지 확인한다.
// 저장소를 가짜로 바꿔 서버에는 아무것도 보내지 않는다.
public class AnalyticsWiringTests
{
    private const BindingFlags Members = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    private static readonly string[] OncePerAction =
    {
        "shop_open", "shop_close", "shop_exit_without_purchase", "inventory_open", "inventory_close", "codex_open",
        "codex_content_viewed", "codex_close", "tutorial_help_open", "game_error"
    };

    private Scene _scene;
    private PlayerStateDto _player;
    private FakeAnalyticsRepository _repository;
    private AnalyticsBinder _consentBinder;
    private AnalyticsScreenBinder _screenBinder;
    private AnalyticsErrorBinder _errorBinder;
    private AnalyticsEventManager _events;
    private ShopManager _shop;
    private CodexManager _codex;

    [SetUp]
    public void SetUp()
    {
        _scene = EditorSceneManager.OpenPreviewScene("Assets/00_Scenes/GameScene.unity");
        Call(Find<GameInstaller>(), "Awake");
        _consentBinder = Find<AnalyticsBinder>();
        _screenBinder = Find<AnalyticsScreenBinder>();
        _errorBinder = Find<AnalyticsErrorBinder>();
        object content = Get(_screenBinder, "_recordContentUseCase");
        _events = (AnalyticsEventManager)Get(content, "_eventManager");
        _shop = (ShopManager)Get(content, "_shopManager");
        _codex = (CodexManager)Get(content, "_codexManager");

        _repository = new FakeAnalyticsRepository();
        object consent = Get(content, "_consentManager");
        Set(_events, "_repository", _repository);
        Set(consent, "_repository", _repository);
        Set(consent, "_getPlayer", (Func<PlayerStateDto>)(() => _player));
        EnterRun((RunManager)Get(content, "_runManager"));
        // 씬을 연 직후의 창 상태를 먼저 읽힌다.
        Call(_screenBinder, "Update");
    }

    [TearDown]
    public void TearDown()
    {
        // 에디터 모드에서는 유니티가 OnDestroy를 부르지 않는다. 남겨 두면 다른 시험의 예외까지 받는다.
        if (_errorBinder != null)
        {
            Call(_errorBinder, "OnDestroy");
        }

        EditorSceneManager.ClosePreviewScene(_scene);
    }

    [TestCase(false, false)]
    [TestCase(true, false)]
    [TestCase(false, true)]
    [TestCase(true, true)]
    public void ConsentDefersTitleSelectionUntilBothScreensAreReady(bool consentFirst, bool hasSave)
    {
        var binder = Find<TitleBinder>();
        var title = Find<TitleView>();
        var consent = Find<AnalyticsConsentView>();
        var menu = (CanvasGroup)Get(binder, "_menu");
        void ShowMenu()
        {
            typeof(TitleBinder).GetMethod("ShowTitle", Members).Invoke(binder, new object[] { true });
            title.Show(hasSave, false);
        }

        if (!consentFirst)
        {
            ShowMenu();
        }
        SignIn("first", "pending");
        Assert.That(consent.gameObject.activeSelf, Is.False);
        if (!consentFirst)
        {
            Assert.That(menu.interactable, Is.True);
        }
        _consentBinder.OpenSettings();
        Assert.That(consent.gameObject.activeSelf, Is.True);
        if (consentFirst)
        {
            ShowMenu();
        }
        var selection = Get(title, "_selection");
        Assert.That(menu.interactable, Is.False);
        Assert.That(binder.IsMenuReady, Is.False);
        Assert.That(Get(selection, "_pending"), Is.Null);

        consent.Hide();
        Assert.That(menu.interactable, Is.True);
        Assert.That(Get(selection, "_pending"), Is.SameAs(Get(title, hasSave ? "_resume" : "_start")));

        _consentBinder.OpenSettings();
        Call(binder, "Close");
        Assert.That(menu.interactable, Is.False);
        Assert.That(Get(selection, "_pending"), Is.Null);
        consent.Hide();
        // 로그아웃하면 로그인 전 타이틀이 열리므로 게임 시작을 고를 수 있다.
        Assert.That(menu.interactable, Is.True);
        Assert.That(binder.IsMenuReady, Is.False);
        Assert.That(Get(selection, "_pending"), Is.SameAs(Get(title, "_start")));
    }

    [Test]
    public void SettingsLabelFollowsCurrentConsentUntilInstallerIsDestroyed()
    {
        var installer = Find<GameInstaller>();
        var button = (UnityEngine.UI.Button)Get(installer, "_analyticsSettings");
        var label = button.GetComponentInChildren<TMPro.TMP_Text>(true);
        Assert.That(label.text, Is.EqualTo("분석 참여 꺼짐"));
        SignIn("first", "accepted");
        Assert.That(label.text, Is.EqualTo("분석 참여 켜짐"));
        SignIn("second", "pending");
        Assert.That(label.text, Is.EqualTo("분석 참여 꺼짐"));
        Call(installer, "OnDestroy");
        SignIn("third", "accepted");
        Assert.That(label.text, Is.EqualTo("분석 참여 꺼짐"));
    }

    [Test]
    public void ResumeReturnsAfterSettingsAndDetailWithoutJoining()
    {
        SignIn("returning", "pending");
        var binder = Find<TitleBinder>();
        typeof(TitleBinder).GetMethod("ShowTitle", Members).Invoke(binder, new object[] { true });
        var title = Find<TitleView>();
        title.Show(true, false);
        var resume = (UnityEngine.UI.Button)Get(title, "_resume");
        var settings = (UnityEngine.UI.Button)Get(Find<GameInstaller>(), "_analyticsSettings");
        var view = Find<AnalyticsConsentView>();
        var detail = (UnityEngine.UI.Button)Get(view, "_detailButton");
        var titleSelection = Get(title, "_selection");
        var selection = Get(view, "_selection");
        Assert.That(Get(titleSelection, "_pending"), Is.SameAs(resume));
        var exit = (UnityEngine.UI.Button)Get(title, "_exit");
        Assert.That(resume.FindSelectableOnDown().FindSelectableOnDown(), Is.SameAs(exit));
        Assert.That(exit.FindSelectableOnDown(), Is.SameAs(settings));
        // 씬에 저장된 RuntimeOnly 호출은 EditMode에서 실행되지 않는다.
        int open = Enumerable.Range(0, settings.onClick.GetPersistentEventCount()).Single(index =>
            settings.onClick.GetPersistentMethodName(index) == nameof(AnalyticsBinder.OpenSettings));
        ((AnalyticsBinder)settings.onClick.GetPersistentTarget(open)).OpenSettings();
        Assert.That(Get(titleSelection, "_pending"), Is.Null);
        Assert.That(Get(selection, "_pending"), Is.SameAs(detail));
        detail.onClick.Invoke();
        var close = (UnityEngine.UI.Button)Get(Find<AnalyticsDetailView>(), "_closeButton");
        Assert.That(Get(selection, "_pending"), Is.SameAs(close));
        close.onClick.Invoke();
        Assert.That(Get(selection, "_pending"), Is.SameAs(detail));
        ((UnityEngine.UI.Button)Get(view, "_closeButton")).onClick.Invoke();
        Assert.That(Get(titleSelection, "_pending"), Is.SameAs(resume));
        Assert.That(_events.WaitingCount, Is.Zero);
        Assert.That(_repository.Sent, Is.Empty);
    }

    [TestCase("game_over")]
    [TestCase("cleared")]
    [TestCase("abandoned")]
    public void ResultDetailsWithoutLifetimeShowOnlyRunTotals(string status)
    {
        var view = Find<RunResultView>();
        Call(view, "Awake");
        var manager = (RunResultManager)Get(Get(view, "_get"), "_manager");
        manager.Restore(new RunResultDto
        {
            RunId = "run",
            Status = status,
            EndingPhase = "result",
            Statistics = new RunStatisticsDto
            {
                RunGoldEarned = 1234,
                RunGoldSpent = 987,
                RunEtherEarned = 51,
                RunEtherSpent = 32
            },
            InitialGrowth = new CodexGrowthDto(),
            FinalState = new RunFinalStateDto { Gold = 77, Ether = 8, CodexGrowth = new CodexGrowthDto() }
        });
        ((UnityEngine.UI.Button)Get(view, "_detailsTab")).onClick.Invoke();
        var scroll = (UnityEngine.UI.ScrollRect)Get(view, "_scroll");
        Assert.That(scroll.gameObject.activeSelf, Is.True);
        string text = ((TMPro.TMP_Text)Get(view, "_details")).text;
        StringAssert.Contains("획득 골드  1,234 G", text);
        StringAssert.Contains("소비 골드  987 G", text);
        StringAssert.Contains("획득 에테르  51", text);
        StringAssert.Contains("소비 에테르  32", text);
        StringAssert.DoesNotContain("누적 골드", text);
        StringAssert.DoesNotContain("누적 에테르", text);
    }

    [Test]
    public void RecoveryCancelAndRelicExitReleaseOnlyTheirOwnTimers()
    {
        var time = (PlayTimeManager)Get(Get(Find<PlayTimeBinder>(), "_trackPlayTimeUseCase"), "_playTimeManager");
        var run = (RunManager)Get(time, "_runManager");
        var buffs = (BuffManager)Get(time, "_buffManager");
        void ResumeTimer()
        {
            ((IDisposable)Get(run, "_timerPause")).Dispose();
            Set(run, "_timerPause", null);
        }
        ResumeTimer();
        // 이 씬에는 상점 마스터가 없으므로 전체 장비 갱신 없이 실제 B02 시계에 잔량을 넣는다.
        ((BuffTimer)Get(buffs, "_timer")).Sync(Guid.NewGuid(), 10000, 2000);
        var view = Find<RecoveryView>();
        Call(view, "Awake");
        view.gameObject.SetActive(true);
        var flow = (GameFlowManager)Get(Get(view, "_get"), "_gameFlowManager");
        var receive = typeof(GameFlowManager).GetMethod("SetRecovery", Members);
        var state = System.Text.Json.JsonSerializer.Deserialize<RecoveryDto>(
            @"{""status"":""recoverable"",""cost"":10,""shortage"":10,""first_action"":{""type"":""refresh_shop""}}");
        receive.Invoke(flow, new object[] { state });
        Assert.That(buffs.IsTimerPaused, Is.True);
        double remaining = buffs.RemainingMs;
        Assert.That(remaining, Is.Positive);
        ((UnityEngine.UI.Button)Get(view, "_giveUp")).onClick.Invoke();
        Assert.That(view.DismissConfirmation(), Is.True);
        Call(view, "LateUpdate");
        Assert.That(buffs.IsTimerPaused, Is.True);
        var bar = Find<RelicBarView>();
        Set(bar, "_state", new RelicStatSummary(Array.Empty<UserRelicDto>()));
        typeof(RelicBarView).GetMethod("ShowManagement", Members).Invoke(bar, new object[] { 0 });
        receive.Invoke(flow, new object[] { null });
        Assert.That(buffs.IsTimerPaused, Is.True);
        Assert.That(buffs.RemainingMs, Is.EqualTo(remaining));
        run.Leave();
        Assert.That(bar.IsOpen, Is.False);
        Assert.That(buffs.IsTimerPaused, Is.True);
        EnterRun(run);
        ResumeTimer();
        Assert.That(buffs.IsTimerPaused, Is.False);
    }

    [Test]
    public void ShopBlocksManagementUntilClosed()
    {
        var bar = Find<RelicBarView>();
        foreach (ShopState state in Enum.GetValues(typeof(ShopState)))
        {
            Set(_shop, "State", state);
            Assert.That(bar.IsManagementBlocked(), Is.EqualTo(state != ShopState.Closed), state.ToString());
        }
    }

    [TestCase(true, true)]
    [TestCase(true, false)]
    [TestCase(false, true)]
    [TestCase(false, false)]
    public void MenuEntryRequiresFreshFinalHold(bool relic, bool keyboard)
    {
        var button = Find<HoldButtonView>();
        var final = (FinalEnhanceUseCase)Get(Find<FinalEnhancePanel>(), "_finalEnhanceUseCase");
        var manager = (EnhanceManager)Get(final, "_enhanceManager");
        var id = Guid.NewGuid();
        Set(Get(manager, "_equipmentManager"), "Active", new EquipmentInstance(
            new EquipmentInstanceDto { InstanceId = id, CurrentLevel = 99, HighestLevel = 99 }));
        Set(manager, "_data", new EnhanceStateDto
        {
            PausedEquipmentId = id,
            Preview = new EnhancePreviewDto { EquipmentId = id, Level = 99, IsFinal = true, IsAffordable = true }
        });
        Assert.That(final.CanExecute, Is.True);
        Set(Find<FinalChallengeBinder>(), "_active", true);
        for (var parent = button.transform; parent != null; parent = parent.parent)
        {
            parent.gameObject.SetActive(true);
        }
        var down = typeof(HoldButtonView).GetMethod("OnPointerDown");
        var pointer = Activator.CreateInstance(down.GetParameters()[0].ParameterType, new object[] { null });
        void Press()
        {
            if (keyboard)
            {
                var read = typeof(HoldButtonView).GetMethod("ReadSpace", Members);
                read.Invoke(button, new object[] { true, false, false });
                read.Invoke(button, new object[] { true, true, true });
                return;
            }
            down.Invoke(button, new[] { pointer });
        }
        void Tick(float seconds) => typeof(HoldButtonView).GetMethod("Advance", Members)
            .Invoke(button, new object[] { seconds });

        // 실제 요청 대신 도전을 시작하는 완료 신호를 센다. 포인터는 버튼 위에 그대로 둔다.
        int attempts = 0;
        Set(button, "Completed", (Action)(() => attempts++));
        Press();
        Tick(1.49f);
        Assert.That((double)Get(button, "_elapsed"), Is.EqualTo(1.49).Within(0.0001));
        if (relic)
        {
            var bar = Find<RelicBarView>();
            ((GameObject)Get(bar, "_popup")).SetActive(true);
            ((Action<bool>)Get(bar, "PopupChanged")).Invoke(true);
            Assert.That(bar.TryDismissManagement(), Is.True);
        }
        else
        {
            var storage = Find<StorageSlotBarView>();
            using var pause = new Pause();
            Set(storage, "_pause", pause);
            ((Action)Get(storage, "Opened")).Invoke();
            var sell = (SellActiveEquipmentUseCase)Get(Find<SellInputView>(), "_sellActiveEquipmentUseCase");
            var blocked = (Func<bool>)sell.GetType().GetProperty("IsStorageBlocked").GetValue(sell);
            Assert.That(blocked(), Is.True);
            Assert.That(Find<RelicBarView>().IsManagementBlocked(), Is.True);
            Set(storage, "_pause", null);
            Assert.That(blocked(), Is.False);
            Assert.That(Find<RelicBarView>().IsManagementBlocked(), Is.False);
        }

        Tick(2f);
        typeof(HoldButtonView).GetMethod("OnPointerUp").Invoke(button, new[] { pointer });
        Assert.That(button.HasPendingInput, Is.False);
        Tick(2f);
        Assert.That(attempts, Is.Zero);
        Press();
        Tick(1.5f);
        Tick(2f);
        Assert.That(attempts, Is.EqualTo(1));
    }

    [Test]
    public void PausedAudioNavigationKeepsForgeInputLockedUntilContinue()
    {
        var actions = (PauseRunUseCase)Get(Find<PauseRunBinder>(), "_actions");
        var requests = (RequestStatusManager)Get(Get(actions, "_pause"), "_requests");
        Assert.That(requests.IsInputLocked, Is.False);
        actions.Pause();
        Assert.That(actions.State, Is.EqualTo(PauseState.Paused));
        var audio = (AudioToggleView)Get(Find<GameInstaller>(), "_pauseAudioToggles");
        foreach (var toggle in audio.GetComponentsInChildren<UnityEngine.UI.Toggle>(true))
        {
            toggle.GetComponent<AudioToggleNavigation>().OnSelect(null);
            Assert.That(requests.IsInputLocked, Is.True);
        }
        actions.Continue();
        Assert.That(requests.IsInputLocked, Is.False);
    }

    [Test]
    public void EscapeClosesStorageBeforeRelicManagement()
    {
        var relic = Find<RelicBarView>();
        ((GameObject)Get(relic, "_popup")).SetActive(true);
        var storage = Find<StorageSlotBarView>();
        storage.enabled = false;
        using var pause = new Pause();
        Set(storage, "_pause", pause);
        var actions = (PauseRunUseCase)Get(Find<PauseRunBinder>(), "_actions");
        actions.Escape();
        Assert.That(storage.BlocksGameplay, Is.False);
        Assert.That(relic.IsOpen, Is.True);
        actions.Escape();
        Assert.That(relic.IsOpen, Is.False);
        Assert.That(actions.State, Is.EqualTo(PauseState.Playing));
    }

    [TestCase("_probabilityDetailPopup")]
    public void EscapeClosesHelpBeforeDetail(string field)
    {
        var tutorial = Find<TutorialView>();
        tutorial.LoadHistory(new[] { "T01" }, false);
        var popup = ((UnityEngine.Component)Get(Find<GameInstaller>(), field)).gameObject;
        popup.SetActive(true);
        tutorial.ShowHelp("T02");
        Assert.That(Get(tutorial, "_help"), Is.EqualTo("T02"));
        var actions = (PauseRunUseCase)Get(Find<PauseRunBinder>(), "_actions");
        actions.Escape();
        Assert.That(Get(tutorial, "_help"), Is.Null);
        Assert.That(popup.activeInHierarchy, Is.True);
        actions.Escape();
        Assert.That(popup.activeSelf, Is.False);
        Assert.That(actions.State, Is.EqualTo(PauseState.Playing));
    }

    [TestCase(true)]
    [TestCase(false)]
    public void 누른_뒤_계정이나_장비가_바뀌면_이전_클릭을_폐기한다(bool changeAccount)
    {
        var view = Find<EquipmentClickView>();
        var useCase = (EnhanceUseCase)Get(view, "_enhanceUseCase");
        object manager = Get(useCase, "_enhanceManager");
        object equipment = Get(manager, "_equipmentManager");
        EquipmentInstance Sword() => new(new EquipmentInstanceDto { InstanceId = Guid.NewGuid(), CurrentLevel = 1 });
        Set(equipment, "Active", Sword());
        view.Initialize(useCase, null, () => true);
        var click = new UnityEngine.EventSystems.PointerEventData(null) { eligibleForClick = true };
        view.OnPointerDown(click);
        Assert.That(click.eligibleForClick, Is.True);
        if (changeAccount)
        {
            ((BuffManager)Get(manager, "_buffManager")).Presentation.BeginAccount();
        }
        else
        {
            Set(equipment, "Active", Sword());
        }
        view.OnPointerClick(click);
        Assert.That(click.eligibleForClick, Is.False);
    }

    [Test]
    public void 도움말_버튼_하나로_여섯_주제를_골라_읽는다()
    {
        var tutorial = Find<TutorialView>();
        tutorial.LoadHistory(new[] { "T01" }, false);
        int opened = 0;
        tutorial.HelpOpened += () => opened++;
        var help = (UnityEngine.UI.Button)Get(Find<GameInstaller>(), "_helpButton");
        var menu = Find<HelpMenuView>();
        help.onClick.Invoke();
        Assert.That(menu.gameObject.activeSelf, Is.True);
        Assert.That(Get(tutorial, "_help"), Is.EqualTo("T02"));
        var read = new List<string>();
        foreach (var button in menu.GetComponentsInChildren<UnityEngine.UI.Button>())
        {
            button.onClick.Invoke();
            read.Add((string)Get(tutorial, "_help"));
        }
        Assert.That(read, Is.EqualTo(new[] { "T02", "T05", "T07", "T08", "T12", "T13" }));
        Assert.That(opened, Is.EqualTo(6));
        help.onClick.Invoke();
        Assert.That(Get(tutorial, "_help"), Is.Null);
        Assert.That(menu.gameObject.activeSelf, Is.False);
    }

    [Test]
    public void 연결한_화면에서_행동마다_한_번만_남긴다()
    {
        SignIn("first", "accepted");
        Act();
        Assert.That(Flush(), Is.EquivalentTo(OncePerAction));
    }

    // 화면이 쓰는 객체와 분석이 지켜보는 객체가 다르면 실제 입력에서는 아무것도 남지 않는다.
    [Test]
    public void 화면과_같은_상점과_도감을_지켜보고_이벤트마다_한_번만_구독한다()
    {
        Assert.That(Get(Get(Find<ShopPopupView>(), "_open"), "_shop"), Is.SameAs(_shop));
        Assert.That(Get(Get(Find<CodexBinder>(), "_open"), "_manager"), Is.SameAs(_codex));
        Assert.That(CountAnalytics(Find<AccountView>(), "SignedIn"), Is.EqualTo(1));
        Assert.That(CountAnalytics(Find<AccountView>(), "SignedOut"), Is.EqualTo(1));
        Assert.That(CountAnalytics(Find<StorageSlotBarView>(), "Opened"), Is.EqualTo(1));
        foreach (string name in new[] { "Completed", "Skipped", "HelpOpened" })
        {
            Assert.That(CountAnalytics(Find<TutorialView>(), name), Is.EqualTo(1), name);
        }
    }

    [TestCase("pending", "분석 참여 꺼짐")]
    [TestCase("declined", "분석 참여 꺼짐")]
    [TestCase("accepted", "분석 참여 켜짐")]
    public void 재로그인하면_설정을_자동으로_열지_않고_저장된_참여_상태를_표시한다(string status, string label)
    {
        SignIn("first", status);
        _consentBinder.OpenSettings();
        Call(_consentBinder, "SignOut");
        SignIn("second", status);
        Assert.That(Find<AnalyticsConsentView>().gameObject.activeSelf, Is.False);
        var consent = (AnalyticsConsentUseCase)Get(_consentBinder, "_consentUseCase");
        Assert.That(AnalyticsText.GetSettingsLabel(consent.Status), Is.EqualTo(label));
        Assert.That(_repository.Sent, Is.Empty);
    }

    [TestCase(null)]
    [TestCase("pending")]
    [TestCase("declined")]
    public void 참여를_확정하기_전에는_하나도_만들지_않는다(string status)
    {
        if (status != null)
        {
            SignIn("first", status);
        }

        Assert.That(Find<AnalyticsConsentView>().gameObject.activeSelf, Is.False);
        Act();
        Assert.That(_events.WaitingCount, Is.EqualTo(0));
        Assert.That(Flush(), Is.Empty);
        Assert.That(_repository.Sent, Is.Empty);
    }

    [Test]
    public void 계정이_바뀌면_앞_계정의_기록을_버리고_새로_한_번씩_남긴다()
    {
        SignIn("first", "accepted");
        Act();
        Assert.That(_events.WaitingCount, Is.EqualTo(OncePerAction.Length));
        Call(_consentBinder, "SignOut");
        // 실제 로그아웃은 회차 종료를 통해 열린 안내와 도움말도 닫는다.
        Call(Find<TutorialView>(), "ResetHistory");
        Assert.That(_events.WaitingCount, Is.EqualTo(0));
        Assert.That(_events.LastAction, Is.Null);

        SignIn("second", "accepted");
        Assert.That(Flush(), Is.Empty);
        Act();
        Assert.That(Flush(), Is.EquivalentTo(OncePerAction));
        Assert.That(_repository.Sent.Select(request => request.SessionId), Is.All.EqualTo("second"));
    }

    // 기획 데이터와 회차가 없으므로 화면을 그리지 않고 상태만 바꾼다.
    private void Act()
    {
        Set(_shop, "State", ShopState.Idle);
        Call(_screenBinder, "Update");
        Set(_shop, "State", ShopState.Closed);
        Call(_screenBinder, "Update");

        var bar = Find<StorageSlotBarView>();
        using var pause = new Pause();
        Set(bar, "_pause", pause);
        ((Action)Get(bar, "Opened")).Invoke();
        Call(_screenBinder, "Update");
        Set(bar, "_pause", null);
        Call(_screenBinder, "Update");

        Set(_codex, "_buffPause", pause);
        Call(_screenBinder, "Update");
        ((Action<string>)Get(Find<CodexView>(), "ContentSelected")).Invoke("R20");
        Set(_codex, "_buffPause", null);
        Call(_screenBinder, "Update");

        var tutorial = Find<TutorialView>();
        tutorial.LoadHistory(new[] { "T01" }, false);
        tutorial.ShowHelp("T02");
        tutorial.ShowHelp("T02");

        LogAssert.Expect(LogType.Exception, new Regex("InvalidOperationException"));
        Debug.LogException(new InvalidOperationException("x"));
    }

    // 들어간 회차가 있는 것처럼 만든다.
    private void EnterRun(RunManager runManager)
    {
        var run = new RunSummaryDto { RunId = "run", Status = "in_progress" };
        ((IDisposable)Get(runManager, "_inputLock")).Dispose();
        Set(runManager, "_inputLock", null);
        Set(runManager, "Run", run);
        object playTime = Get(Get(Find<PlayTimeBinder>(), "_trackPlayTimeUseCase"), "_playTimeManager");
        Set(playTime, "_run", run);
        Set(_shop, "Snapshot", new ShopStateDto { Slots = Array.Empty<ShopSlotDto>() });
    }

    private void SignIn(string account, string status)
    {
        _player = new PlayerStateDto
        {
            SessionId = account,
            Profile = new ProfileDto { LoginId = account },
            Analytics = new AnalyticsPreferenceDto { ParticipationStatus = status, NoticeVersion = AnalyticsPreference.NoticeVersion }
        };
        // AccountView로 알리면 타이틀이 서버에서 저장을 확인하므로 분석만 부른다.
        Call(_consentBinder, "SignIn");
    }

    private string[] Flush()
    {
        _events.FlushAsync().GetAwaiter().GetResult();
        return _repository.Sent.SelectMany(request => request.Payload.GetProperty("events").EnumerateArray())
            .Select(sent => sent.GetProperty("event_type").GetString()).ToArray();
    }

    // 씬에 둘 이상 있으면 실패한다.
    private T Find<T>() where T : Component
    {
        return _scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<T>(true)).Single();
    }

    private static int CountAnalytics(object target, string eventName)
    {
        var handlers = (Delegate)Get(target, eventName);
        return handlers.GetInvocationList().Count(handler =>
            handler.Target is AnalyticsBinder or AnalyticsScreenBinder or AnalyticsTutorialBinder or RecordTutorialUseCase);
    }

    private static object Get(object target, string name)
    {
        FieldInfo field = target.GetType().GetField(name, Members);
        Assert.That(field, Is.Not.Null, name);
        return field.GetValue(target);
    }

    private static void Set(object target, string name, object value)
    {
        PropertyInfo property = target.GetType().GetProperty(name, Members);
        if (property != null)
        {
            property.SetValue(target, value);
            return;
        }

        target.GetType().GetField(name, Members).SetValue(target, value);
    }

    private static void Call(object target, string name)
    {
        target.GetType().GetMethod(name, Members).Invoke(target, null);
    }

    private class Pause : IDisposable
    {
        public void Dispose()
        {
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
