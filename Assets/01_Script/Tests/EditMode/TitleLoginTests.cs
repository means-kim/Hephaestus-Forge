using System;
using System.Linq;
using System.Reflection;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// 실제 GameScene에서 타이틀과 로그인 창의 흐름을 확인한다. 저장소를 가짜로 바꿔 서버에는 아무것도 보내지 않는다.
public class TitleLoginTests
{
    private const BindingFlags Members = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    private Scene _scene;
    private FakeRunRepository _runs;
    private FakeAuthRepository _auth;
    private AuthManager _authManager;
    private MasterDataManager _masterData;
    private TitleBinder _binder;
    private TitleView _title;
    private LoginPopupView _popup;
    private AccountView _account;
    private SignInView _signIn;
    private SignUpView _signUp;
    private CanvasGroup _menu;

    [SetUp]
    public void SetUp()
    {
        _scene = EditorSceneManager.OpenPreviewScene("Assets/00_Scenes/GameScene.unity");
        _title = Find<TitleView>();
        Call(_title, "Awake");
        Call(Find<GameInstaller>(), "Awake");
        _binder = Find<TitleBinder>();
        _popup = Find<LoginPopupView>();
        _account = Find<AccountView>();
        _signIn = Find<SignInView>();
        _signUp = Find<SignUpView>();
        _menu = (CanvasGroup)Get(_binder, "_menu");

        var runManager = (RunManager)Get(Get(_binder, "_checkRunUseCase"), "_runManager");
        _runs = new FakeRunRepository();
        Set(runManager, "_runRepository", _runs);
        _masterData = (MasterDataManager)Get(runManager, "_masterDataManager");
        _auth = new FakeAuthRepository();
        _authManager = (AuthManager)Get(Get(_account, "_signOutUseCase"), "_authManager");
        Set(_authManager, "_authRepository", _auth);
    }

    [TearDown]
    public void TearDown()
    {
        Call(Find<AnalyticsErrorBinder>(), "OnDestroy");
        EditorSceneManager.ClosePreviewScene(_scene);
    }

    [Test]
    public void 처음에는_로그인_창_없이_타이틀만_보인다()
    {
        Assert.That(_title.gameObject.activeSelf, Is.True);
        Assert.That(_menu.interactable, Is.True);
        Assert.That(TitleButton("_start").gameObject.activeSelf, Is.True);
        Assert.That(TitleButton("_exit").gameObject.activeSelf, Is.True);
        Assert.That(TitleButton("_resume").gameObject.activeSelf, Is.False);
        Assert.That(Pending(_title), Is.SameAs(TitleButton("_start")));
        Assert.That(_popup.gameObject.activeSelf, Is.False);
        Assert.That(_account.gameObject.activeSelf, Is.False);
        Assert.That(TitleButton("_reset").gameObject.activeSelf, Is.False);
        Assert.That(_binder.IsMenuReady, Is.False);
        Assert.That(_runs.Checks, Is.Zero);
    }

    [TestCase("_closeButton")]
    [TestCase("_backButton")]
    [TestCase("ESC")]
    public void 게임_시작으로_연_창을_닫으면_게임_시작을_다시_고른다(string how)
    {
        TitleButton("_start").onClick.Invoke();
        Assert.That(_popup.gameObject.activeSelf, Is.True);
        Assert.That(_signIn.gameObject.activeSelf, Is.True);
        Assert.That(Pending(_popup), Is.SameAs(_signIn.FirstInput));
        // 뒤쪽 메뉴는 키보드와 마우스 모두 막는다.
        Assert.That(_menu.interactable, Is.False);
        Assert.That(Pending(_title), Is.Null);
        Assert.That(_popup.GetComponent<Image>().raycastTarget, Is.True);
        Assert.That(_popup.transform.GetSiblingIndex(), Is.GreaterThan(_title.transform.GetSiblingIndex()));
        Assert.That(_popup.transform.GetSiblingIndex(), Is.GreaterThan(_account.transform.GetSiblingIndex()));

        Close(how);
        Assert.That(_popup.gameObject.activeSelf, Is.False);
        Assert.That(_menu.interactable, Is.True);
        Assert.That(Pending(_title), Is.SameAs(TitleButton("_start")));
        Assert.That(_runs.Starts, Is.Zero);
    }

    [TestCase("_backButton")]
    [TestCase("ESC")]
    public void 회원가입은_같은_창에서_바뀌고_뒤로가면_로그인으로_돌아온다(string how)
    {
        TitleButton("_start").onClick.Invoke();
        ((Button)Get(_signIn, "_openSignUpButton")).onClick.Invoke();
        Assert.That(_signIn.gameObject.activeSelf, Is.False);
        Assert.That(_signUp.gameObject.activeSelf, Is.True);
        Assert.That(_signUp.transform.parent, Is.SameAs(_signIn.transform.parent));
        Assert.That(Pending(_popup), Is.SameAs(_signUp.FirstInput));

        if (how == "ESC")
        {
            Call(_popup, "Back");
        }
        else
        {
            ((Button)Get(_signUp, how)).onClick.Invoke();
        }
        Assert.That(_popup.gameObject.activeSelf, Is.True);
        Assert.That(_signIn.gameObject.activeSelf, Is.True);
        Assert.That(_signUp.gameObject.activeSelf, Is.False);
    }

    [Test]
    public void 가입_화면에서도_X는_창을_닫고_다시_열면_로그인부터_보인다()
    {
        TitleButton("_start").onClick.Invoke();
        ((Button)Get(_signIn, "_openSignUpButton")).onClick.Invoke();
        Close("_closeButton");
        Assert.That(_popup.gameObject.activeSelf, Is.False);
        TitleButton("_start").onClick.Invoke();
        Assert.That(_signIn.gameObject.activeSelf, Is.True);
        Assert.That(_signUp.gameObject.activeSelf, Is.False);
    }

    [TestCase(null)]
    [TestCase("game_over")]
    public void 게임_시작으로_로그인하고_진행_중인_회차가_없으면_한_번만_시작한다(string status)
    {
        _runs.Status = status;
        TitleButton("_start").onClick.Invoke();
        TitleButton("_start").onClick.Invoke();
        SignIn();
        Assert.That(_popup.gameObject.activeSelf, Is.False);
        Assert.That(_runs.Starts, Is.EqualTo(1));
        // 응답을 잃었으므로 다시 조회한 메뉴를 보여 주고 또 시작하지 않는다.
        Assert.That(_runs.Checks, Is.EqualTo(2));
        Assert.That(TitleButton("_resume").gameObject.activeSelf, Is.True);
    }

    [Test]
    public void 진행_중인_회차가_있으면_시작하지_않고_메뉴를_보여_준다()
    {
        _runs.Status = "in_progress";
        TitleButton("_start").onClick.Invoke();
        SignIn();
        Assert.That(_runs.Starts, Is.Zero);
        Assert.That(_menu.interactable, Is.True);
        Assert.That(Pending(_title), Is.SameAs(TitleButton("_resume")));
        Assert.That(TitleButton("_newGame").gameObject.activeSelf, Is.True);
        Assert.That(_account.gameObject.activeSelf, Is.True);
        Assert.That(TitleButton("_reset").gameObject.activeSelf, Is.True);
        Assert.That(_binder.IsMenuReady, Is.True);
    }

    [Test]
    public void 확인하지_않은_결과가_있으면_시작하지_않고_결과를_연다()
    {
        Set(_masterData, "Rules", EquipmentTestData.CreateMasterData().Rules);
        _runs.Status = "game_over";
        _runs.Result = new RunResultDto
        {
            RunId = "run",
            Status = "game_over",
            EndingPhase = "result",
            Statistics = new RunStatisticsDto(),
            InitialGrowth = new CodexGrowthDto(),
            FinalState = new RunFinalStateDto { CodexGrowth = new CodexGrowthDto() }
        };
        Call(Find<RunResultView>(), "Awake");
        TitleButton("_start").onClick.Invoke();
        SignIn();
        Assert.That(_runs.Starts, Is.Zero);
        Assert.That(((WatchRunUseCase)Get(_binder, "_watchRunUseCase")).HasResult, Is.True);
        Assert.That(_title.gameObject.activeSelf, Is.False);
    }

    [Test]
    public void 조회에_실패하면_이유와_함께_다시_로그인하게_하고_그_로그인은_시작하지_않는다()
    {
        // 실제 통신처럼 로그인 알림이 모두 끝난 뒤에 실패가 도착한다.
        var error = new RequestFailedException(RequestFailure.Transient, null);
        _runs.PendingCheck = new UniTaskCompletionSource<RpcResponseDto<RunEntryDto>>();
        TitleButton("_start").onClick.Invoke();
        SignIn();
        Assert.That(_menu.interactable, Is.False);
        Assert.That(_runs.Starts, Is.Zero);
        _runs.PendingCheck.TrySetException(error);
        Assert.That(_runs.Starts, Is.Zero);
        Assert.That(_auth.SignOuts, Is.EqualTo(1));
        Assert.That(_popup.gameObject.activeSelf, Is.True);
        Assert.That(Message(), Is.EqualTo(AuthMessage.From(error)));

        _runs.PendingCheck = null;
        SignIn();
        Assert.That(_runs.Starts, Is.Zero);
        Assert.That(TitleButton("_start").gameObject.activeSelf, Is.True);
        Assert.That(_binder.IsMenuReady, Is.True);
    }

    [Test]
    public void 창을_닫은_뒤의_로그인은_자동으로_시작하지_않는다()
    {
        TitleButton("_start").onClick.Invoke();
        Close("_closeButton");
        SignIn();
        Assert.That(_runs.Starts, Is.Zero);
    }

    [Test]
    public void 로그인한_뒤_게임_시작을_연달아_눌러도_한_번만_보낸다()
    {
        SignIn();
        _runs.Pending = new UniTaskCompletionSource<RpcResponseDto<RunEntryDto>>();
        TitleButton("_start").onClick.Invoke();
        TitleButton("_start").onClick.Invoke();
        Assert.That(_popup.gameObject.activeSelf, Is.False);
        Assert.That(_runs.Starts, Is.EqualTo(1));
        _runs.Pending.TrySetException(new RequestAbandonedException(null));
        Assert.That(_runs.Starts, Is.EqualTo(1));
    }

    [Test]
    public void 직접_로그아웃하면_창_없이_로그인_전_타이틀로_돌아간다()
    {
        _runs.Status = "in_progress";
        SignIn();
        ((Button)Get(_account, "_signOutButton")).onClick.Invoke();
        Assert.That(_auth.SignOuts, Is.EqualTo(1));
        Assert.That(_popup.gameObject.activeSelf, Is.False);
        Assert.That(_account.gameObject.activeSelf, Is.False);
        Assert.That(TitleButton("_reset").gameObject.activeSelf, Is.False);
        Assert.That(TitleButton("_resume").gameObject.activeSelf, Is.False);
        Assert.That(Pending(_title), Is.SameAs(TitleButton("_start")));
    }

    [TestCase(AuthFailure.SessionExpired)]
    [TestCase(AuthFailure.SessionReplaced)]
    public void 세션이_끝나면_이유를_적은_창을_연다(AuthFailure failure)
    {
        SignIn();
        _runs.Error = new AuthFailureException(failure);
        _binder.Open();
        Assert.That(_popup.gameObject.activeSelf, Is.True);
        Assert.That(Message(), Is.EqualTo(AuthMessage.From(_runs.Error)));
        Assert.That(_menu.interactable, Is.False);
        Close("ESC");
        Assert.That(Pending(_title), Is.SameAs(TitleButton("_start")));
    }

    [Test]
    public void 요청을_보내는_동안에는_닫거나_다시_보내지_않는다()
    {
        TitleButton("_start").onClick.Invoke();
        Set(_signIn, "IsBusy", true);
        var message = (TMPro.TMP_Text)Get(_signIn, "_messageText");
        message.text = "보내는 중";
        ((Button)Get(_signIn, "_signInButton")).onClick.Invoke();
        ((Button)Get(_signIn, "_openSignUpButton")).onClick.Invoke();
        Assert.That(message.text, Is.EqualTo("보내는 중"));
        Assert.That(_signUp.gameObject.activeSelf, Is.False);
        foreach (string how in new[] { "_closeButton", "_backButton", "ESC" })
        {
            Close(how);
            Assert.That(_popup.gameObject.activeSelf, Is.True, how);
        }
    }

    private void Close(string how)
    {
        if (how == "ESC")
        {
            Call(_popup, "Back");
            return;
        }

        object owner = how == "_closeButton" ? _popup : _signIn;
        ((Button)Get(owner, how)).onClick.Invoke();
    }

    // 서버 응답 대신 로그인에 성공했다는 알림만 보낸다.
    private void SignIn()
    {
        Set(_authManager, "Player", new PlayerStateDto
        {
            SessionId = "session",
            Profile = new ProfileDto { LoginId = "tester" },
            Analytics = new AnalyticsPreferenceDto { ParticipationStatus = "pending", NoticeVersion = AnalyticsPreference.NoticeVersion }
        });
        typeof(LoginPopupView).GetMethod("Complete", Members).Invoke(_popup, new object[] { "tester" });
    }

    private string Message() => ((TMPro.TMP_Text)Get(_signIn, "_messageText")).text;

    private Button TitleButton(string field) => (Button)Get(_title, field);

    private static object Pending(object view) => Get(Get(view, "_selection"), "_pending");

    private T Find<T>() where T : Component
    {
        return _scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<T>(true)).Single();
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

    private class FakeAuthRepository : AuthRepository
    {
        public FakeAuthRepository() : base(null)
        {
        }

        public int SignOuts { get; private set; }

        public override DateTime? SessionExpiresAt => null;

        public override UniTask SignOutAsync()
        {
            SignOuts++;
            return UniTask.CompletedTask;
        }
    }

    private class FakeRunRepository : RunRepository
    {
        public FakeRunRepository() : base(null)
        {
        }

        // 저장된 회차의 상태. 저장이 없으면 null이다.
        public string Status { get; set; }
        public RunResultDto Result { get; set; }
        public Exception Error { get; set; }
        public UniTaskCompletionSource<RpcResponseDto<RunEntryDto>> Pending { get; set; }
        public UniTaskCompletionSource<RpcResponseDto<RunEntryDto>> PendingCheck { get; set; }
        public int Starts { get; private set; }
        public int Checks { get; private set; }

        // 게임 화면까지 들어가지 않도록 서버가 처리한 뒤 응답을 잃은 것으로 한다.
        public override UniTask<RpcResponseDto<RunEntryDto>> StartAsync(string executionId, RunVersion replaced)
        {
            Starts++;
            Status = "in_progress";
            return Pending?.Task
                ?? UniTask.FromException<RpcResponseDto<RunEntryDto>>(new RequestAbandonedException(new TimeoutException()));
        }

        public override UniTask<RpcResponseDto<RunEntryDto>> LoadAsync(string mode, string executionId)
        {
            Assert.That(mode, Is.EqualTo("check"));
            Checks++;
            if (PendingCheck != null)
            {
                return PendingCheck.Task;
            }
            if (Error != null)
            {
                return UniTask.FromException<RpcResponseDto<RunEntryDto>>(Error);
            }

            var run = Status == null ? null : new RunSummaryDto { RunId = "run", Status = Status, BalanceVersionId = "test" };
            return UniTask.FromResult(new RpcResponseDto<RunEntryDto>
            {
                Success = true,
                SaveVersion = 5,
                Result = new RunEntryDto { Run = run, RunResult = Result }
            });
        }
    }
}
