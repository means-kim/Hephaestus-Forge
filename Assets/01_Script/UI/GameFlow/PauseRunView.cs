using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// 패널을 닫아도 ESC와 일시정지 버튼을 받는 상위 오브젝트에 붙인다.
public class PauseRunView : MonoBehaviour
{
    [SerializeField] private AudioClip _pauseSound;
    [SerializeField] private AudioClip _settingsSound;
    [SerializeField] private AudioClip _confirmSound;
    [SerializeField] private AudioClip _denySound;
    private readonly ContentSoundPlayer _sounds = new();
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
        if (_actions != null)
        {
            throw new System.InvalidOperationException("이미 연결된 일시정지 화면입니다.");
        }
        _actions = actions;
        _pause.onClick.AddListener(Pause);
        _resume.onClick.AddListener(actions.Continue);
        _title.onClick.AddListener(Save);
        _retry.onClick.AddListener(Save);
        _withoutSave.onClick.AddListener(actions.WarnLoss);
        _acceptLoss.onClick.AddListener(AcceptLoss);
        _back.onClick.AddListener(actions.CancelLoss);
        if (isActiveAndEnabled)
        {
            OnEnable();
        }
    }

    private void OnEnable()
    {
        if (_actions == null)
        {
            return;
        }
        _actions.Changed -= Draw;
        _actions.Changed += Draw;
        _cancel.action.performed -= Escape;
        _cancel.action.performed += Escape;
        Draw();
    }

    private void OnDisable()
    {
        _sounds.Stop();
        if (_actions == null)
        {
            return;
        }
        _actions.Changed -= Draw;
        if (_cancel != null && _cancel.action != null)
        {
            _cancel.action.performed -= Escape;
        }
    }

    private void Escape(InputAction.CallbackContext context)
    {
        if (isActiveAndEnabled)
        {
            var before = _actions.State;
            _actions.Escape();
            if (before == PauseState.Playing && _actions.State == PauseState.Paused)
            {
                _sounds.Play(this, _pauseSound);
            }
        }
    }

    private void Pause()
    {
        if (!_actions.Available || _actions.State != PauseState.Playing)
        {
            return;
        }
        _actions.Pause();
        // 직접 누른 일시정지 버튼이 다른 입력 잠금에 막힌 경우에만 거절음을 낸다.
        _sounds.Play(this, _actions.State == PauseState.Paused ? _pauseSound : _denySound);
    }

    private void AcceptLoss()
    {
        if (_actions.Available && _actions.State == PauseState.ConfirmLoss)
        {
            _sounds.Play(this, _confirmSound);
            _actions.AcceptLoss();
        }
    }

    // 설정 화면이 실제로 열린 시점에만 호출한다.
    public void PlaySettingsOpened() => _sounds.Play(this, _settingsSound);

    private void Save() => _actions.SaveAndLeaveAsync().Forget();

    private void Draw()
    {
        if (_panel == null || _message == null)
        {
            return;
        }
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
        _actions.EndScene();
        if (_pause != null)
        {
            _pause.onClick.RemoveListener(Pause);
        }
        if (_resume != null)
        {
            _resume.onClick.RemoveListener(_actions.Continue);
        }
        if (_title != null)
        {
            _title.onClick.RemoveListener(Save);
        }
        if (_retry != null)
        {
            _retry.onClick.RemoveListener(Save);
        }
        if (_withoutSave != null)
        {
            _withoutSave.onClick.RemoveListener(_actions.WarnLoss);
        }
        if (_acceptLoss != null)
        {
            _acceptLoss.onClick.RemoveListener(AcceptLoss);
        }
        if (_back != null)
        {
            _back.onClick.RemoveListener(_actions.CancelLoss);
        }
    }
}
