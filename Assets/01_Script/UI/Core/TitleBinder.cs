using System;
using Cysharp.Threading.Tasks;
using UnityEngine;

// 타이틀 메뉴의 선택을 로그인, 회차 시작과 이어하기로 연결한다. 확인하지 않은 결과가 있으면 메뉴보다 먼저 연다.
public class TitleBinder : MonoBehaviour
{
    [SerializeField] private TitleView _titleView;
    [SerializeField] private CanvasGroup _menu;
    [SerializeField] private AccountView _accountView;
    [SerializeField] private LoginPopupView _loginPopup;

    private CheckRunUseCase _checkRunUseCase;
    private StartRunUseCase _startRunUseCase;
    private ContinueRunUseCase _continueRunUseCase;
    private LeaveRunUseCase _leaveRunUseCase;
    private WatchRunUseCase _watchRunUseCase;
    private EndingBinder _endingBinder;
    private bool _isBusy;
    private int _accountVersion;
    // 게임 시작을 눌러 로그인하는 중이다. 저장 조회가 끝나면 한 번만 쓰고 지운다.
    private bool _startsAfterSignIn;

    public event Action NewRunStarted;

    // 로그인한 메뉴가 열려 있고 처리 중인 선택이 없다.
    public bool IsMenuReady => _accountView.IsSignedIn && _menu.blocksRaycasts && _menu.interactable && !_isBusy;

    public void SetConsentOpen(bool open) => _titleView.SetConsentOpen(open);

    public void BindAnalyticsSettings(UnityEngine.UI.Button settings) => _titleView.BindAnalyticsSettings(settings);

    public void Initialize(
        CheckRunUseCase checkRunUseCase, StartRunUseCase startRunUseCase, ContinueRunUseCase continueRunUseCase,
        LeaveRunUseCase leaveRunUseCase, WatchRunUseCase watchRunUseCase, EndingBinder endingBinder)
    {
        _checkRunUseCase = checkRunUseCase;
        _startRunUseCase = startRunUseCase;
        _continueRunUseCase = continueRunUseCase;
        _leaveRunUseCase = leaveRunUseCase;
        _watchRunUseCase = watchRunUseCase;
        _endingBinder = endingBinder;
        _accountView.SignedIn += OpenAccount;
        _accountView.SignedOut += Close;
        _accountView.LoginRequired += OpenLogin;
        _loginPopup.Initialize();
        _loginPopup.SignedIn += CompleteLogin;
        _loginPopup.Dismissed += CancelLogin;
        _leaveRunUseCase.Left += OnLeft;
        _watchRunUseCase.Entered += Hide;
        _watchRunUseCase.SessionLost += Open;
        _titleView.StartRequested += RequestStart;
        _titleView.ReplaceRequested += StartRun;
        _titleView.ResumeRequested += ContinueRun;
        _titleView.ExitRequested += Quit;
        ShowSignedOut();
    }

    private void OnDestroy()
    {
        if (_leaveRunUseCase == null)
        {
            return;
        }

        _accountView.SignedIn -= OpenAccount;
        _accountView.SignedOut -= Close;
        _accountView.LoginRequired -= OpenLogin;
        _loginPopup.SignedIn -= CompleteLogin;
        _loginPopup.Dismissed -= CancelLogin;
        _leaveRunUseCase.Left -= OnLeft;
        _watchRunUseCase.Entered -= Hide;
        _watchRunUseCase.SessionLost -= Open;
        _titleView.StartRequested -= RequestStart;
        _titleView.ReplaceRequested -= StartRun;
        _titleView.ResumeRequested -= ContinueRun;
        _titleView.ExitRequested -= Quit;
    }

    // Application.Quit은 에디터에서 아무 일도 하지 않으므로 플레이 모드를 끝낸다.
    private static void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    // 회차가 끝나서 나왔으면 엔딩이나 결과를 열고, 아니면 타이틀 메뉴를 연다.
    private void OnLeft()
    {
        if (!ShowResult(true))
        {
            Open();
        }
    }

    // 결과 화면에서 타이틀로 돌아왔을 때도 부른다.
    public void Open()
    {
        // 로그아웃하면서 회차를 나온 경우에는 로그인 전 타이틀이 열린다.
        if (_accountView.IsSignedIn)
        {
            RunAsync(OpenAsync).Forget();
        }
    }

    private void OpenAccount()
    {
        _accountVersion++;
        Open();
    }

    private void Close()
    {
        _accountVersion++;
        _startsAfterSignIn = false;
        _leaveRunUseCase.Execute();
        _watchRunUseCase.CloseResult();
        ShowSignedOut();
    }

    // 로그인 전에는 로그인 창을 먼저 연다. 로그인에 성공하면 이 선택을 이어서 처리한다.
    private void RequestStart()
    {
        if (_accountView.IsSignedIn)
        {
            StartRun();
            return;
        }

        _startsAfterSignIn = true;
        OpenLogin(string.Empty);
    }

    private void OpenLogin(string message)
    {
        _titleView.SetLoginOpen(true);
        _loginPopup.Open(message);
    }

    private void CompleteLogin(string loginId)
    {
        _titleView.SetLoginOpen(false);
        _accountView.Show(loginId);
    }

    private void CancelLogin()
    {
        _startsAfterSignIn = false;
        _titleView.SetLoginOpen(false);
    }

    private void Hide()
    {
        _titleView.gameObject.SetActive(false);
        _accountView.gameObject.SetActive(false);
    }

    private void StartRun()
    {
        RunAsync(() => EnterAsync(StartNewRunAsync)).Forget();
    }

    private async UniTask StartNewRunAsync()
    {
        int version = _accountVersion;
        await _startRunUseCase.ExecuteAsync();
        if (version == _accountVersion)
        {
            NewRunStarted?.Invoke();
        }
    }

    private void ContinueRun()
    {
        RunAsync(() => EnterAsync(_continueRunUseCase.ExecuteAsync)).Forget();
    }

    private async UniTask OpenAsync()
    {
        int version = _accountVersion;
        ShowTitle(false);
        _accountView.gameObject.SetActive(true);
        RunEntryDto entry = await _checkRunUseCase.ExecuteAsync();
        if (version != _accountVersion)
        {
            return;
        }
        bool starts = _startsAfterSignIn;
        _startsAfterSignIn = false;
        if (ShowResult(false))
        {
            Hide();
            return;
        }

        // 확인하지 않은 결과가 남아 있으면 자동으로 시작하지 않는다.
        bool hasProgress = entry.HasRunInProgress || _watchRunUseCase.HasResult;
        if (starts && !hasProgress)
        {
            await EnterAsync(StartNewRunAsync);
            return;
        }

        ShowTitle(true);
        _titleView.SetSignedIn(true);
        _titleView.Show(entry.HasRunInProgress, entry.IsCodexComplete);
    }

    // 결과 화면은 결과를 받으면 스스로 열린다. isCleared는 방금 +100에 성공해 초심 탄생부터 보여 주는 경우다.
    private bool ShowResult(bool isCleared)
    {
        if (!_watchRunUseCase.IsEnding)
        {
            return _watchRunUseCase.HasResult;
        }

        return isCleared ? _endingBinder.PlayClear() : _endingBinder.Restore();
    }

    private async UniTask EnterAsync(Func<UniTask> enter)
    {
        int version = _accountVersion;
        try
        {
            await enter();
        }
        catch (Exception exception) when (exception is RequestAbandonedException or RunRejectedException)
        {
            if (version != _accountVersion)
            {
                return;
            }
            // 서버에서 처리됐을 수도 있으므로 메뉴를 다시 만든다.
            Debug.LogWarning(exception);
            await OpenAsync();
        }
    }

    private void ShowSignedOut()
    {
        ShowTitle(true);
        _titleView.SetSignedIn(false);
        _titleView.Show(false, false);
    }

    // 메뉴가 없는 타이틀은 저장을 확인하는 동안 뒤의 게임 화면을 가린다.
    private void ShowTitle(bool hasMenu)
    {
        _titleView.gameObject.SetActive(true);
        _menu.alpha = hasMenu ? 1f : 0f;
        _menu.blocksRaycasts = hasMenu;
        _menu.interactable = hasMenu;
        if (!hasMenu)
        {
            _titleView.Show(false, false);
        }
    }

    private async UniTaskVoid RunAsync(Func<UniTask> action)
    {
        if (_isBusy)
        {
            return;
        }

        int version = _accountVersion;
        _isBusy = true;
        try
        {
            await action();
        }
        catch (Exception exception)
        {
            if (version != _accountVersion)
            {
                return;
            }
            // 저장 정보를 받지 못했거나 세션이 끝났으면 다시 로그인하게 한다.
            Debug.LogWarning(exception);
            _accountView.SignOut(AuthMessage.From(exception));
        }
        finally
        {
            _isBusy = false;
            // 이전 요청의 입력 잠금이 풀린 뒤 마지막 로그인만 다시 조회한다.
            if (version != _accountVersion && this != null && _accountView.IsSignedIn)
            {
                Open();
            }
        }
    }
}
