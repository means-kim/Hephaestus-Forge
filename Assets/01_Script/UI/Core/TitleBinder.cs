using System;
using Cysharp.Threading.Tasks;
using UnityEngine;

// 로그인하면 타이틀 메뉴를 열고 선택을 회차 시작과 이어하기로 연결한다.
public class TitleBinder : MonoBehaviour
{
    [SerializeField] private TitleView _titleView;
    [SerializeField] private CanvasGroup _menu;
    [SerializeField] private AccountView _accountView;

    private CheckRunUseCase _checkRunUseCase;
    private StartRunUseCase _startRunUseCase;
    private ContinueRunUseCase _continueRunUseCase;
    private LeaveRunUseCase _leaveRunUseCase;
    private bool _isBusy;

    public void Initialize(
        CheckRunUseCase checkRunUseCase, StartRunUseCase startRunUseCase, ContinueRunUseCase continueRunUseCase,
        LeaveRunUseCase leaveRunUseCase)
    {
        _checkRunUseCase = checkRunUseCase;
        _startRunUseCase = startRunUseCase;
        _continueRunUseCase = continueRunUseCase;
        _leaveRunUseCase = leaveRunUseCase;
        _accountView.SignedIn += Open;
        _accountView.SignedOut += Close;
        _leaveRunUseCase.Left += Open;
        _titleView.StartRequested += StartRun;
        _titleView.ReplaceRequested += StartRun;
        _titleView.ResumeRequested += ContinueRun;
        _titleView.ExitRequested += Application.Quit;
        ShowTitle(false);
    }

    private void OnDestroy()
    {
        if (_leaveRunUseCase == null)
        {
            return;
        }

        _accountView.SignedIn -= Open;
        _accountView.SignedOut -= Close;
        _leaveRunUseCase.Left -= Open;
        _titleView.StartRequested -= StartRun;
        _titleView.ReplaceRequested -= StartRun;
        _titleView.ResumeRequested -= ContinueRun;
        _titleView.ExitRequested -= Application.Quit;
    }

    private void Open()
    {
        // 로그아웃하면서 회차를 나온 경우에는 로그인 화면이 열린다.
        if (_accountView.IsSignedIn)
        {
            RunAsync(OpenAsync).Forget();
        }
    }

    private void Close()
    {
        _leaveRunUseCase.Execute();
        ShowTitle(false);
    }

    private void StartRun()
    {
        RunAsync(() => EnterAsync(_startRunUseCase.ExecuteAsync)).Forget();
    }

    private void ContinueRun()
    {
        RunAsync(() => EnterAsync(_continueRunUseCase.ExecuteAsync)).Forget();
    }

    private async UniTask OpenAsync()
    {
        ShowTitle(false);
        _accountView.gameObject.SetActive(true);
        RunEntryDto entry = await _checkRunUseCase.ExecuteAsync();
        ShowTitle(true);
        _titleView.Show(entry.HasRunInProgress, entry.IsCodexComplete);
    }

    private async UniTask EnterAsync(Func<UniTask> enter)
    {
        try
        {
            await enter();
            _titleView.gameObject.SetActive(false);
            _accountView.gameObject.SetActive(false);
        }
        catch (Exception exception) when (exception is RequestAbandonedException or RunRejectedException)
        {
            // 서버에서 처리됐을 수도 있으므로 메뉴를 다시 만든다.
            Debug.LogWarning(exception);
            await OpenAsync();
        }
    }

    // 메뉴가 없는 타이틀은 로그인 화면의 배경이 되고 뒤의 게임 화면을 가린다.
    private void ShowTitle(bool hasMenu)
    {
        _titleView.gameObject.SetActive(true);
        _menu.alpha = hasMenu ? 1f : 0f;
        _menu.blocksRaycasts = hasMenu;
    }

    private async UniTaskVoid RunAsync(Func<UniTask> action)
    {
        if (_isBusy)
        {
            return;
        }

        _isBusy = true;
        try
        {
            await action();
        }
        catch (Exception exception)
        {
            // 저장 정보를 받지 못했거나 세션이 끝났으면 다시 로그인하게 한다.
            Debug.LogWarning(exception);
            _accountView.SignOut(AuthMessage.From(exception));
        }
        finally
        {
            _isBusy = false;
        }
    }
}
