using System;
using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 타이틀에서 연 설정에 현재 상태를 표시한다. 닫기와 상세 열람은 선택을 저장하지 않는다.
public class AnalyticsConsentView : MonoBehaviour
{
    [SerializeField] private TMP_Text _titleText;
    [SerializeField] private TMP_Text _bodyText;
    [SerializeField] private TMP_Text _statusText;
    [SerializeField] private TMP_Text _messageText;
    [SerializeField] private Button _detailButton;
    [SerializeField] private Button _declineButton;
    [SerializeField] private Button _acceptButton;
    [SerializeField] private Button _closeButton;
    [SerializeField] private AnalyticsDetailView _detailView;

    private AnalyticsConsentUseCase _consentUseCase;
    private readonly MenuSelection _selection = new();
    private int _choiceId;
    private bool _isVisible;

    internal event Action<bool> VisibilityChanged;

    public void Initialize(AnalyticsConsentUseCase consentUseCase)
    {
        _consentUseCase = consentUseCase;
        _titleText.text = AnalyticsText.Title;
        _bodyText.text = AnalyticsText.Body;
        _detailView.Initialize(CloseDetail);
        SetNavigation(_detailButton, null, _declineButton);
        SetNavigation(_declineButton, _detailButton, _acceptButton);
        SetNavigation(_acceptButton, _declineButton, null);
        _closeButton.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnDown = _detailButton };
        // 상세 보기는 참여 선택으로 처리하지 않는다.
        _detailButton.onClick.AddListener(() => _selection.Change(transform, _detailView.Show()));
        _declineButton.onClick.AddListener(() => ChooseAsync(false).Forget());
        _acceptButton.onClick.AddListener(() => ChooseAsync(true).Forget());
        _closeButton.onClick.AddListener(Hide);
        Hide();
    }

    private void SetNavigation(Button button, Button left, Button right)
    {
        button.navigation = new Navigation
        {
            mode = Navigation.Mode.Explicit,
            selectOnLeft = left,
            selectOnRight = right,
            selectOnUp = _closeButton
        };
    }

    private void CloseDetail()
    {
        _detailView.Hide();
        _selection.Change(transform, _detailButton);
    }

    private void LateUpdate()
    {
        _selection.Apply();
    }

    public void Show()
    {
        if (_isVisible)
        {
            return;
        }

        _consentUseCase.Changed += RefreshStatus;
        _consentUseCase.SaveCompleted += ShowSaveResult;
        gameObject.SetActive(true);
        _detailView.Hide();
        _closeButton.gameObject.SetActive(true);
        SetChoosing(true, true, _consentUseCase.DeclineSaveFailed ? AnalyticsText.DeclineFailed : string.Empty);
        NotifyVisibility(true);
        _selection.Change(transform, _detailButton);
    }

    // 다시 연 창은 최신 저장 결과만 표시하고 이전 클릭의 응답으로 닫지 않는다.
    public void Hide()
    {
        Unsubscribe();
        _choiceId++;
        _selection.Change(transform, null);
        gameObject.SetActive(false);
        NotifyVisibility(false);
    }

    private void OnDestroy()
    {
        Unsubscribe();
    }

    private void Unsubscribe()
    {
        if (_consentUseCase != null)
        {
            _consentUseCase.Changed -= RefreshStatus;
            _consentUseCase.SaveCompleted -= ShowSaveResult;
        }
    }

    private void ShowSaveResult(bool saved)
    {
        _messageText.text = saved ? string.Empty :
            _consentUseCase.DeclineSaveFailed ? AnalyticsText.DeclineFailed : AnalyticsText.Failed;
    }

    private void NotifyVisibility(bool visible)
    {
        if (_isVisible == visible)
        {
            return;
        }

        _isVisible = visible;
        VisibilityChanged?.Invoke(visible);
    }

    private async UniTaskVoid ChooseAsync(bool isAccepted)
    {
        int choiceId = ++_choiceId;
        bool isSaved = false;
        // 참여를 저장하는 동안에도 거절할 수 있다.
        try
        {
            UniTask<bool> choice = _consentUseCase.ChooseAsync(isAccepted);
            SetChoosing(false, isAccepted, AnalyticsText.Saving);
            isSaved = await choice;
        }
        catch (Exception exception)
        {
            Debug.LogWarning(exception);
        }

        if (choiceId != _choiceId)
        {
            return;
        }

        if (isSaved)
        {
            Hide();
            return;
        }

        SetChoosing(true, true, isAccepted ? AnalyticsText.Failed : AnalyticsText.DeclineFailed);
    }

    private void SetChoosing(bool canAccept, bool canDecline, string message)
    {
        _acceptButton.interactable = canAccept;
        _declineButton.interactable = canDecline;
        _messageText.text = message;
        RefreshStatus();
    }

    private void RefreshStatus()
    {
        _statusText.text = AnalyticsText.GetStatus(_consentUseCase.Status);
    }
}
