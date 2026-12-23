using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// 패널을 닫아도 ESC와 일시정지 버튼을 받는 상위 오브젝트에 붙인다.
public class PauseRunView : MonoBehaviour
{
    [SerializeField] private InputActionReference _cancel;
    [SerializeField] private GameObject _panel;
    [SerializeField] private TMP_Text _message;
    [SerializeField] private Button _pause;
    [SerializeField] private Button _resume;
    [SerializeField] private Button _title;
    [SerializeField] private Button _retry;
    [SerializeField] private Button _withoutSave;
    [SerializeField] private Button _acceptLoss;
    [SerializeField] private Button _back;
    private PauseRunUseCase _actions;

    public void Initialize(PauseRunUseCase actions)
    {
        _actions = actions;
        _actions.Changed += Draw;
        _cancel.action.performed += Escape;
        _pause.onClick.AddListener(actions.Pause);
        _resume.onClick.AddListener(actions.Continue);
        _title.onClick.AddListener(Save);
        _retry.onClick.AddListener(Save);
        _withoutSave.onClick.AddListener(actions.WarnLoss);
        _acceptLoss.onClick.AddListener(actions.AcceptLoss);
        _back.onClick.AddListener(actions.CancelLoss);
        Draw();
    }

    private void Escape(InputAction.CallbackContext context)
    {
        if (isActiveAndEnabled)
        {
            _actions.Escape();
        }
    }

    private void Save() => _actions.SaveAndLeaveAsync().Forget();

    private void Draw()
    {
        var state = _actions.State;
        _panel.SetActive(state != PauseState.Playing);
        bool paused = state == PauseState.Paused && _actions.Available;
        _resume.gameObject.SetActive(paused);
        _title.gameObject.SetActive(paused);
        _retry.gameObject.SetActive(state == PauseState.Failed);
        _withoutSave.gameObject.SetActive(state == PauseState.Failed);
        _acceptLoss.gameObject.SetActive(state == PauseState.ConfirmLoss);
        _back.gameObject.SetActive(state == PauseState.ConfirmLoss);
        _message.text = state switch
        {
            PauseState.Waiting => "진행 중인 결과를 확인하고 있습니다.",
            PauseState.Saving => "진행 상황을 저장하고 있습니다.",
            PauseState.Failed => "저장하지 못했습니다. 다시 시도해 주세요.",
            PauseState.ConfirmLoss => "저장하지 않고 타이틀로 이동하면 마지막 저장 이후의 진행을 잃을 수 있습니다. 이동할까요?",
            _ => "일시정지"
        };
    }

    private void OnDestroy()
    {
        if (_actions == null)
        {
            return;
        }
        _actions.Changed -= Draw;
        _cancel.action.performed -= Escape;
        _pause.onClick.RemoveListener(_actions.Pause);
        _resume.onClick.RemoveListener(_actions.Continue);
        _title.onClick.RemoveListener(Save);
        _retry.onClick.RemoveListener(Save);
        _withoutSave.onClick.RemoveListener(_actions.WarnLoss);
        _acceptLoss.onClick.RemoveListener(_actions.AcceptLoss);
        _back.onClick.RemoveListener(_actions.CancelLoss);
    }
}
