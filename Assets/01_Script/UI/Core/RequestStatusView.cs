using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// 서버 요청 중 화면 전체의 입력을 막고 지연과 실패를 안내한다. 한글 폰트가 없어 영어로 표시한다.
public class RequestStatusView : MonoBehaviour
{
    [SerializeField] private GameObject _panel;
    [SerializeField] private TMP_Text _messageText;
    [SerializeField] private Button _retryButton;
    [SerializeField] private Button _titleButton;
    [SerializeField] private Button _confirmButton;
    [SerializeField] private Button _cancelButton;

    private RequestStatusUseCase _requestStatusUseCase;

    public void Initialize(RequestStatusUseCase requestStatusUseCase)
    {
        _requestStatusUseCase = requestStatusUseCase;
        _requestStatusUseCase.Changed += Show;
        _retryButton.onClick.AddListener(_requestStatusUseCase.Retry);
        _titleButton.onClick.AddListener(ShowLeaveWarning);
        _confirmButton.onClick.AddListener(_requestStatusUseCase.ReturnToTitle);
        _cancelButton.onClick.AddListener(ShowFailure);
    }

    private void OnDestroy()
    {
        if (_requestStatusUseCase != null)
        {
            _requestStatusUseCase.Changed -= Show;
        }
    }

    // 이 오브젝트의 투명한 배경이 클릭을 막는다.
    private void Show(RequestStatus status)
    {
        gameObject.SetActive(status != RequestStatus.Idle);
        // 선택된 버튼이나 입력란이 키보드 입력을 받지 않게 한다.
        EventSystem.current.SetSelectedGameObject(null);
        if (status == RequestStatus.Failed)
        {
            ShowFailure();
            return;
        }

        _panel.SetActive(status == RequestStatus.Delayed);
        ShowMessage("Connection is slow. Please wait...", false, false);
    }

    private void ShowFailure()
    {
        ShowMessage("Could not reach the server.\nThe game is paused.", true, false);
    }

    private void ShowLeaveWarning()
    {
        ShowMessage("Progress that was not saved will be lost.\nReturn to title?", false, true);
    }

    private void ShowMessage(string message, bool isFailure, bool isLeaving)
    {
        bool hasPanel = isFailure || isLeaving;
        _panel.SetActive(hasPanel || _panel.activeSelf);
        _messageText.text = message;
        _retryButton.gameObject.SetActive(isFailure);
        _titleButton.gameObject.SetActive(isFailure);
        _confirmButton.gameObject.SetActive(isLeaving);
        _cancelButton.gameObject.SetActive(isLeaving);
    }
}
