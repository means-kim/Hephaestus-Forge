using UnityEngine;

// 회생 안내를 연결하고, 골드가 모자란 채로 강화를 누르면 경고를 다시 보여 준다. 유물 창이 열려 있으면 숨긴다.
public class RecoveryBinder : MonoBehaviour
{
    [SerializeField] private RecoveryView _recoveryView;
    [SerializeField] private CanvasGroup _canvasGroup;
    [SerializeField] private RelicBarView _relicBarView;

    private ShowCurrencyChangesUseCase _showCurrencyChangesUseCase;

    public void Initialize(
        GetRecoveryUseCase getRecoveryUseCase, AbandonRunUseCase abandonRunUseCase,
        RequestStatusManager requestStatusManager, GetRelicInfoUseCase getRelicInfoUseCase,
        ShowCurrencyChangesUseCase showCurrencyChangesUseCase)
    {
        _showCurrencyChangesUseCase = showCurrencyChangesUseCase;
        _showCurrencyChangesUseCase.NoticeRequested += Warn;
        _relicBarView.PopupChanged += OnPopupChanged;
        _recoveryView.Initialize(
            getRecoveryUseCase, abandonRunUseCase, requestStatusManager,
            relicId => getRelicInfoUseCase.GetRelic(relicId).Name);
    }

    public bool DismissConfirmation() => _recoveryView.DismissConfirmation();

    private void OnDestroy()
    {
        if (_showCurrencyChangesUseCase != null)
        {
            _showCurrencyChangesUseCase.NoticeRequested -= Warn;
            _relicBarView.PopupChanged -= OnPopupChanged;
        }
    }

    private void OnPopupChanged(bool isOpen)
    {
        _canvasGroup.alpha = isOpen ? 0 : 1;
        _canvasGroup.blocksRaycasts = !isOpen;
    }

    private void Warn(CurrencyNotice notice)
    {
        if (notice.Type == CurrencyNoticeType.GoldInsufficient)
        {
            _recoveryView.Warn();
        }
    }
}
