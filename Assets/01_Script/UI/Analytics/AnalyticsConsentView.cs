using System;
using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// 분석 참여를 묻고 선택을 저장한다. 최초 안내와 타이틀 설정이 함께 쓴다. 어두운 배경이 뒤의 클릭을 막는다.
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
    private int _choiceId;
    private bool _isVisible;

    internal event Action<bool> VisibilityChanged;

    public void Initialize(AnalyticsConsentUseCase consentUseCase)
    {
        _consentUseCase = consentUseCase;
        _titleText.text = AnalyticsText.Title;
        _bodyText.text = AnalyticsText.Body;
        _detailView.Initialize();
        // 상세 보기는 참여 선택으로 처리하지 않는다.
        _detailButton.onClick.AddListener(_detailView.Show);
        _declineButton.onClick.AddListener(() => ChooseAsync(false).Forget());
        _acceptButton.onClick.AddListener(() => ChooseAsync(true).Forget());
        _closeButton.onClick.AddListener(Hide);
        Hide();
    }

    // 최초 안내는 고르기 전에 닫을 수 없다. 저장에 실패하면 닫고 게임을 할 수 있게 한다.
    public void Show(bool canClose)
    {
        gameObject.SetActive(true);
        _detailView.Hide();
        _closeButton.gameObject.SetActive(canClose);
        SetChoosing(true, true, _consentUseCase.DeclineSaveFailed ? AnalyticsText.DeclineFailed : string.Empty);
        if (EventSystem.current != null)
        {
            // 직전에 누른 버튼이 키보드 입력을 받지 않게 한다.
            EventSystem.current.SetSelectedGameObject(null);
        }
        NotifyVisibility(true);
    }

    // 보내던 선택은 계속 저장하고 화면에만 반영하지 않는다.
    public void Hide()
    {
        _choiceId++;
        gameObject.SetActive(false);
        NotifyVisibility(false);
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

        _closeButton.gameObject.SetActive(true);
        SetChoosing(true, true, isAccepted ? AnalyticsText.Failed : AnalyticsText.DeclineFailed);
    }

    private void SetChoosing(bool canAccept, bool canDecline, string message)
    {
        _acceptButton.interactable = canAccept;
        _declineButton.interactable = canDecline;
        _messageText.text = message;
        _statusText.text = AnalyticsText.GetStatus(_consentUseCase.Status);
    }
}
