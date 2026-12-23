using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 타이틀 메뉴나 경고창이 닫혀도 살아 있는 상위 오브젝트에 붙인다.
public class SaveScreenView : MonoBehaviour
{
    [SerializeField] private Button _reset;
    [SerializeField] private GameObject _dialog;
    [SerializeField] private TMP_Text _message;
    [SerializeField] private SaveResetHoldView _hold;
    [SerializeField] private Image _progress;
    [SerializeField] private Button _cancel;
    [SerializeField] private Button _confirm;
    private SaveScreenUseCase _actions;
    private bool _unfocused;
    private bool _paused;

    public void Initialize(SaveScreenUseCase actions)
    {
        if (_actions != null)
        {
            throw new System.InvalidOperationException("이미 연결된 저장 화면입니다.");
        }
        _actions = actions;
        _hold.Initialize(actions);
        _actions.Changed += Draw;
        _reset.onClick.AddListener(actions.Warn);
        _cancel.onClick.AddListener(actions.Cancel);
        _confirm.onClick.AddListener(actions.Confirm);
        Draw();
    }

    private void Draw()
    {
        var state = _actions.State;
        bool warning = state is SaveScreenState.Warning or SaveScreenState.Holding;
        _reset.interactable = state == SaveScreenState.Closed;
        _dialog.SetActive(state != SaveScreenState.Closed);
        _hold.gameObject.SetActive(warning);
        _cancel.gameObject.SetActive(warning);
        _confirm.gameObject.SetActive(!warning && state is not (SaveScreenState.Sending or SaveScreenState.SigningOut));
        _progress.fillAmount = _actions.Progress;
        _message.richText = false;
        _message.text = state switch
        {
            SaveScreenState.Recovered => _actions.Message ?? "저장 데이터에 문제가 있어 같은 회차의 정상 백업으로 복구했습니다.",
            SaveScreenState.NoBackup => (_actions.Message ?? "복구할 수 있는 백업이 없어 진행을 중단했습니다. 데이터는 초기화하지 않았습니다.")
                + "\n저장 상태를 다시 확인하려면 로그인해 주세요.",
            SaveScreenState.Warning or SaveScreenState.Holding =>
                "게임 데이터를 초기화하면 되돌릴 수 없습니다.\n진행 상황, 재화, 장비, 유물과 시너지, 도감, 영구 성장, 최고 기록과 누적 통계, "
                + "튜토리얼과 최초 연출 기록, 백업이 삭제되고 기존 저장 세션이 종료됩니다.\n"
                + "계정은 유지되며 분석 데이터에는 별도 보관 정책이 적용됩니다.\n초기화하려면 초기화 버튼을 3초간 누르세요.",
            SaveScreenState.Sending => "게임 데이터를 초기화하고 있습니다.",
            SaveScreenState.SigningOut => "로그인 화면으로 돌아가고 있습니다.",
            SaveScreenState.Conflict => "저장 정보 또는 요청이 일치하지 않아 초기화를 중단했습니다.\n다시 로그인해 최신 저장 상태를 확인해 주세요.",
            SaveScreenState.Rejected => "초기화 요청이 거절되었습니다. 계정 상태를 확인한 뒤 다시 시도해 주세요.",
            SaveScreenState.Unknown => "초기화 결과를 확인할 수 없습니다. 타이틀에서 다시 로그인해 저장 상태를 확인해 주세요.",
            SaveScreenState.Completed => "게임 데이터를 초기화했습니다. 계정은 유지됩니다. 타이틀에서 다시 로그인해 주세요.",
            _ => ""
        };
    }

    private void Update()
    {
        if (_actions?.State == SaveScreenState.Holding)
        {
            _progress.fillAmount = _actions.Progress;
            _actions.TickAsync().Forget();
        }
    }

    private void OnApplicationFocus(bool focused)
    {
        _unfocused = !focused;
        _hold.SetBlocked(_unfocused || _paused);
    }

    private void OnApplicationPause(bool paused)
    {
        _paused = paused;
        _hold.SetBlocked(_unfocused || _paused);
    }

    private void OnDisable() => _actions?.Cancel();

    private void OnDestroy()
    {
        if (_actions == null)
        {
            return;
        }
        _actions.Changed -= Draw;
        _actions.Disconnect();
        _reset.onClick.RemoveListener(_actions.Warn);
        _cancel.onClick.RemoveListener(_actions.Cancel);
        _confirm.onClick.RemoveListener(_actions.Confirm);
    }
}
