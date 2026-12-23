using System;
using UnityEngine;

// 로그인과 로그아웃을 분석 참여에 알리고, 아직 고르지 않았거나 수집 항목이 바뀐 계정에 안내를 연다.
public class AnalyticsBinder : MonoBehaviour
{
    [SerializeField] private AnalyticsConsentView _consentView;

    private AnalyticsConsentUseCase _consentUseCase;
    private AccountView _accountView;

    // 타이틀이 안내 뒤의 버튼 선택을 보류하고 닫힌 뒤 다시 예약한다.
    public event Action<bool> VisibilityChanged
    {
        add => _consentView.VisibilityChanged += value;
        remove => _consentView.VisibilityChanged -= value;
    }

    public void Initialize(AnalyticsConsentUseCase consentUseCase, AccountView accountView)
    {
        _consentUseCase = consentUseCase;
        _accountView = accountView;
        _consentView.Initialize(consentUseCase);
        _accountView.SignedIn += SignIn;
        _accountView.SignedOut += SignOut;
    }

    // 타이틀의 설정 버튼이 부른다.
    public void OpenSettings()
    {
        _consentView.Show(true);
    }

    private void OnDestroy()
    {
        if (_accountView == null)
        {
            return;
        }

        _accountView.SignedIn -= SignIn;
        _accountView.SignedOut -= SignOut;
    }

    private void SignIn()
    {
        _consentUseCase.SignIn();
        if (_consentUseCase.Status == AnalyticsParticipation.Pending)
        {
            _consentView.Show(false);
        }
    }

    private void SignOut()
    {
        _consentUseCase.SignOut();
        _consentView.Hide();
    }
}
