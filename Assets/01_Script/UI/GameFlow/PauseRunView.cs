using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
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
    [SerializeField] private GameObject _surface;
    [SerializeField] private TMP_Text _waitingMessage;
    [SerializeField] private TMP_Text _message;
    [SerializeField] private Button _pause;
    [SerializeField] private Button _resume;
    [SerializeField] private Button _title;
    [SerializeField] private Button _retry;
    [SerializeField] private Button _withoutSave;
    [SerializeField] private Button _acceptLoss;
    [SerializeField] private Button _back;
    private PauseRunUseCase _actions;
    private int? _panelOrder;
    private readonly MenuSelection _selection = new();
    private readonly FocusReturnGuard _returned = new();
    private PauseState? _selectedState;
    private AudioToggleView _audioSettings;

    // 안내 화면(10)보다 위, 저장 안내(25)와 통신 상태(30)보다 아래다.
    private const int PanelOrder = 22;

    public RectTransform PauseButton => (RectTransform)_pause.transform;

    public void Initialize(PauseRunUseCase actions)
    {
        if (_actions != null)
        {
            throw new System.InvalidOperationException("이미 연결된 일시정지 화면입니다.");
        }
        _actions = actions;
        _audioSettings = _panel.GetComponentInChildren<AudioToggleView>(true);
        _pause.onClick.AddListener(Pause);
        _resume.onClick.AddListener(Continue);
        _title.onClick.AddListener(Save);
        _retry.onClick.AddListener(Save);
        _withoutSave.onClick.AddListener(WarnLoss);
        _acceptLoss.onClick.AddListener(AcceptLoss);
        _back.onClick.AddListener(CancelLoss);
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
        _selectedState = null;
        _selection.Change(transform, null);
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

    private void OnApplicationFocus(bool focused)
    {
        if (focused)
        {
            _returned.Return();
        }
    }

    private void OnApplicationPause(bool paused)
    {
        if (!paused)
        {
            _returned.Return();
        }
    }

    private void Escape(InputAction.CallbackContext context)
    {
        if (isActiveAndEnabled && !_returned.IsBlocking)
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
        if (_returned.IsBlocking)
        {
            return;
        }
        if (!_actions.Available || _actions.State != PauseState.Playing)
        {
            return;
        }
        _actions.Pause();
        // 직접 누른 일시정지 버튼이 다른 입력 잠금에 막힌 경우에만 거절음을 낸다.
        _sounds.Play(this, _actions.State == PauseState.Paused ? _pauseSound : _denySound);
        if (EventSystem.current != null)
        {
            // 선택이 남으면 ESC로 계속한 뒤 Enter가 다시 일시정지를 누른다.
            EventSystem.current.SetSelectedGameObject(null);
        }
    }

    private void AcceptLoss()
    {
        if (_returned.IsBlocking)
        {
            return;
        }
        if (_actions.Available && _actions.State == PauseState.ConfirmLoss)
        {
            _sounds.Play(this, _confirmSound);
            _actions.AcceptLoss();
        }
    }

    // 설정 화면이 실제로 열린 시점에만 호출한다.
    public void PlaySettingsOpened() => _sounds.Play(this, _settingsSound);

    private void Continue()
    {
        if (!_returned.IsBlocking)
        {
            _actions.Continue();
        }
    }

    private void Save()
    {
        if (!_returned.IsBlocking)
        {
            _actions.SaveAndLeaveAsync().Forget();
        }
    }

    private void WarnLoss()
    {
        if (!_returned.IsBlocking)
        {
            _actions.WarnLoss();
        }
    }

    private void CancelLoss()
    {
        if (!_returned.IsBlocking)
        {
            _actions.CancelLoss();
        }
    }

    private void LateUpdate()
    {
        _returned.Tick();
        _selection.Apply();
    }

    private void SelectMenu(PauseState state)
    {
        if (_selectedState == state)
        {
            return;
        }
        // 저장 없이 나가기에서 취소하면 그 안내를 열었던 버튼으로 돌아간다.
        Button target = state switch
        {
            PauseState.Paused => _resume,
            PauseState.Failed when _selectedState == PauseState.ConfirmLoss => _withoutSave,
            PauseState.Failed => _retry,
            PauseState.ConfirmLoss => _back,
            _ => null
        };
        _selectedState = state;
        _selection.Change(transform, target);
    }

    private void Draw()
    {
        if (_panel == null || _message == null)
        {
            return;
        }
        var state = _actions.State;
        _panel.SetActive(state != PauseState.Playing);
        RaisePanel(state);
        bool paused = state == PauseState.Paused && _actions.Available;
        _resume.gameObject.SetActive(paused);
        _title.gameObject.SetActive(paused);
        if (_audioSettings != null)
        {
            _audioSettings.gameObject.SetActive(paused);
        }
        bool failed = state == PauseState.Failed && _actions.Available;
        bool confirming = state == PauseState.ConfirmLoss && _actions.Available;
        _retry.gameObject.SetActive(failed);
        _withoutSave.gameObject.SetActive(failed);
        _acceptLoss.gameObject.SetActive(confirming);
        _back.gameObject.SetActive(confirming);
        DrawMessage(state);
        SelectMenu(_actions.Available ? state : PauseState.Playing);
    }

    private void DrawMessage(PauseState state)
    {
        // 복귀 뒤 축복 검이 중앙을 가린다. 입력을 막는 패널은 유지하고 대기 문구만 위로 옮긴다.
        bool connected = _surface != null && _waitingMessage != null;
        bool separate = connected && state == PauseState.Waiting;
        if (_surface != null)
        {
            _surface.SetActive(!separate);
        }
        if (_waitingMessage != null)
        {
            _waitingMessage.gameObject.SetActive(separate);
        }
        var message = separate ? _waitingMessage : _message;
        message.text = state switch
        {
            PauseState.Waiting => "진행 중인 결과를 확인하고 있습니다.",
            PauseState.Saving => "진행 상황을 저장하고 있습니다.",
            PauseState.Failed => "저장하지 못했습니다. 다시 시도해 주세요.",
            PauseState.ConfirmLoss => "저장하지 않고 타이틀로 이동하면 마지막 저장 이후의 진행을 잃을 수 있습니다. 이동할까요?",
            _ => "일시정지"
        };
    }

    // 씬에서 일시정지 창은 안내 화면보다 아래 캔버스다. 그대로 두면 계속하기가 가려지고 클릭도 막힌다.
    private void RaisePanel(PauseState state)
    {
        if (!_panel.TryGetComponent(out Canvas canvas))
        {
            return;
        }
        _panelOrder ??= canvas.sortingOrder;
        // 결과를 기다리는 동안에는 재생 중인 엔딩이나 결과 연출을 가리지 않는다.
        canvas.sortingOrder = state == PauseState.Waiting ? _panelOrder.Value : PanelOrder;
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
            _resume.onClick.RemoveListener(Continue);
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
            _withoutSave.onClick.RemoveListener(WarnLoss);
        }
        if (_acceptLoss != null)
        {
            _acceptLoss.onClick.RemoveListener(AcceptLoss);
        }
        if (_back != null)
        {
            _back.onClick.RemoveListener(CancelLoss);
        }
    }
}
