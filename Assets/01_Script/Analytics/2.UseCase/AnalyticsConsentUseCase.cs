using System;
using Cysharp.Threading.Tasks;

// 분석 참여 안내에 필요한 상태를 알려 주고 선택을 저장한다.
public class AnalyticsConsentUseCase
{
    private readonly AnalyticsConsentManager _consentManager;

    public AnalyticsConsentUseCase(AnalyticsConsentManager consentManager)
    {
        _consentManager = consentManager;
    }

    public AnalyticsParticipation Status => _consentManager.Status;

    public event Action Changed
    {
        add => _consentManager.Changed += value;
        remove => _consentManager.Changed -= value;
    }

    public bool DeclineSaveFailed => _consentManager.DeclineSaveFailed;

    public event Action<bool> SaveCompleted
    {
        add => _consentManager.SaveCompleted += value;
        remove => _consentManager.SaveCompleted -= value;
    }

    public void SignIn()
    {
        _consentManager.SignIn();
    }

    public void SignOut()
    {
        _consentManager.SignOut();
    }

    public UniTask<bool> ChooseAsync(bool isAccepted)
    {
        return _consentManager.ChooseAsync(isAccepted);
    }
}
