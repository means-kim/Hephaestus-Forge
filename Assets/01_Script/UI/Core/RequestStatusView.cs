using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// 서버 요청 중 화면 전체의 입력을 막고 지연과 실패를 안내한다.
public class RequestStatusView : MonoBehaviour
{
    [SerializeField] private GameObject _panel;
    [SerializeField] private TMP_Text _messageText;
    [SerializeField] private Button _retryButton;
    [SerializeField] private Button _titleButton;
    [SerializeField] private Button _confirmButton;
    [SerializeField] private Button _cancelButton;

    private readonly MenuSelection _selection = new();
    private RequestStatusUseCase _requestStatusUseCase;

    public void Initialize(RequestStatusUseCase requestStatusUseCase)
    {
        _requestStatusUseCase = requestStatusUseCase;
        _requestStatusUseCase.Changed += Show;
        _retryButton.onClick.AddListener(_requestStatusUseCase.Retry);
        _titleButton.onClick.AddListener(ShowLeaveWarning);
        _confirmButton.onClick.AddListener(_requestStatusUseCase.ReturnToTitle);
        _cancelButton.onClick.AddListener(CancelLeave);
        Link(_retryButton, _titleButton);
        Link(_confirmButton, _cancelButton);
    }

    // 버튼은 세로로 놓인다. 방향키가 안내 뒤의 게임 버튼으로 넘어가지 않게 두 버튼끼리만 잇는다.
    private static void Link(Button upper, Button lower)
    {
        SaveButtonFocus.Attach(upper);
        SaveButtonFocus.Attach(lower);
        upper.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnDown = lower };
        lower.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnUp = upper };
    }

    private void LateUpdate() => _selection.Apply();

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
        var system = EventSystem.current;
        if (system != null)
        {
            system.SetSelectedGameObject(null);
        }
        if (status == RequestStatus.Failed)
        {
            ShowFailure();
            return;
        }

        _panel.SetActive(status == RequestStatus.Delayed);
        ShowMessage("서버 응답이 늦어지고 있습니다.\n잠시만 기다려 주세요.", false, false);
        _selection.Change(transform, null);
    }

    private void ShowFailure()
    {
        ShowMessage("서버에 연결할 수 없습니다.\n게임을 일시정지했습니다.", true, false);
        _selection.Change(transform, _retryButton);
    }

    // 손실 경고를 취소하면 경고를 연 버튼으로 돌아간다.
    private void CancelLeave()
    {
        ShowFailure();
        _selection.Change(transform, _titleButton);
    }

    private void ShowLeaveWarning()
    {
        ShowMessage("저장하지 않은 진행 상황은 사라집니다.\n타이틀로 돌아가시겠습니까?", false, true);
        // 진행을 잃는 선택은 기본값으로 두지 않는다.
        _selection.Change(transform, _cancelButton);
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
