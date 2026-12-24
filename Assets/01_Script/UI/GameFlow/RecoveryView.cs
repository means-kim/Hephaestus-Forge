using System;
using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class RecoveryView : MonoBehaviour
{
    [SerializeField] private GameObject _notice;
    [SerializeField] private TMP_Text _shortage;
    [SerializeField] private TMP_Text _advice;
    [SerializeField] private GameObject _confirmation;
    [SerializeField] private Button _giveUp;
    [SerializeField] private Button _yes;
    [SerializeField] private Button _no;
    [SerializeField] private RectTransform _goldWrapper;
    [SerializeField] private CanvasGroup _flame;
    [SerializeField] private CanvasGroup _storageGlow;
    [SerializeField] private CanvasGroup _saleGlow;
    [SerializeField] private CanvasGroup _shopGlow;
    [SerializeField] private CanvasGroup _relicGlow;
    [SerializeField] private AudioSource _warning;

    private GetRecoveryUseCase _get;
    private AbandonRunUseCase _abandon;
    private RequestStatusManager _requests;
    private Func<string, string> _name;
    private RecoveryDto _current;
    private CanvasGroup _glow;
    private Vector2 _rest;
    private float _age;
    private Vector3 _labelScale;
    private float _heat;
    private bool _busy;
    private int _generation;
    private IDisposable _confirmationLock;
    private bool _releaseAfterInput;

    // 안내 화면(10)보다 위, 도감 완성(20)과 일시정지 창(22)보다 아래다.
    private const int ConfirmationOrder = 12;

    public event Action Abandoned;

    public void Initialize(GetRecoveryUseCase get, AbandonRunUseCase abandon,
        RequestStatusManager requests, Func<string, string> relicName)
    {
        if (_get != null)
        {
            _get.Changed -= Refresh;
        }
        CloseConfirmation();
        _generation++;
        _busy = false;
        _get = get;
        _abandon = abandon;
        _requests = requests;
        _name = relicName;
        _get.Changed += Refresh;
        Refresh();
    }

    private void Awake()
    {
        _giveUp.onClick.AddListener(Ask);
        _yes.onClick.AddListener(Confirm);
        _no.onClick.AddListener(Cancel);
    }

    private void OnEnable() => Refresh();

    private void OnDestroy()
    {
        CloseConfirmation();
        if (_get != null)
        {
            _get.Changed -= Refresh;
        }
        if (_giveUp != null)
        {
            _giveUp.onClick.RemoveListener(Ask);
        }
        if (_yes != null)
        {
            _yes.onClick.RemoveListener(Confirm);
        }
        if (_no != null)
        {
            _no.onClick.RemoveListener(Cancel);
        }
    }

    private void OnDisable()
    {
        _generation++;
        _busy = false;
        Clear();
    }

    private void Clear()
    {
        CloseConfirmation();
        if (_current != null)
        {
            if (_shortage != null)
            {
                _shortage.transform.localScale = _labelScale;
            }
            if (_goldWrapper != null)
            {
                _goldWrapper.anchoredPosition = _rest;
            }
            if (_flame != null)
            {
                _flame.alpha = _heat;
            }
            if (_warning != null)
            {
                _warning.Stop();
            }
            _current = null;
        }
        ResetGlow(_storageGlow);
        ResetGlow(_saleGlow);
        ResetGlow(_shopGlow);
        ResetGlow(_relicGlow);
        _glow = null;
        if (_notice != null)
        {
            _notice.SetActive(false);
        }
    }

    private static void ResetGlow(CanvasGroup glow)
    {
        if (glow != null)
        {
            glow.alpha = 0;
        }
    }

    private void Refresh()
    {
        if (!isActiveAndEnabled)
        {
            return;
        }
        ShowRecovery(_get?.Execute());
    }

    private void ShowRecovery(RecoveryDto next)
    {
        if (_current != null && ReferenceEquals(next, _current))
        {
            return;
        }
        Clear();
        if (next == null)
        {
            return;
        }
        // 같은 회차로 다시 들어와도 이전 안내의 포기 응답은 새 안내에 적용하지 않는다.
        _generation++;
        _busy = false;
        _current = next;
        if (_goldWrapper != null)
        {
            _rest = _goldWrapper.anchoredPosition;
        }
        _labelScale = _shortage.transform.localScale;
        if (_flame != null)
        {
            _heat = _flame.alpha;
            _flame.alpha *= 0.4f;
        }
        _notice.SetActive(true);
        _shortage.text = $"<color=#FF675C>강화에 {next.Shortage:N0} G 부족</color>";
        var action = next.FirstAction;
        _advice.text = RecoveryText.Advice(next, action?.RelicId == null ? null : _name?.Invoke(action.RelicId));
        _glow = action?.Type switch
        {
            RecoveryActionDto.StoreEquipment or RecoveryActionDto.SwapEquipment => _storageGlow,
            RecoveryActionDto.SellEquipment => action.SlotIndex.HasValue ? _storageGlow : _saleGlow,
            RecoveryActionDto.PurchaseRelic or RecoveryActionDto.RefreshShop => _shopGlow,
            RecoveryActionDto.MoveRelic => _relicGlow,
            _ => null
        };
        Warn();
    }

    public void Warn()
    {
        if (_current == null)
        {
            return;
        }
        _age = 0;
        if (_glow != null)
        {
            _glow.alpha = 1;
        }
        _shortage.transform.localScale = _labelScale;
        if (_warning != null)
        {
            _warning.Play();
        }
    }

    private void Update()
    {
        if (_current == null)
        {
            return;
        }
        _age += Time.unscaledDeltaTime;
        if (_glow != null)
        {
            _glow.alpha = 0.7f + (0.3f * Mathf.Cos(_age * 6));
        }
        _shortage.transform.localScale = _labelScale * ShortageScale(_age);
        float shake = Mathf.Max(0, 1 - (_age / 0.35f)) * Mathf.Sin(_age * 85);
        if (_goldWrapper != null)
        {
            _goldWrapper.anchoredPosition = _rest + (Vector2.right * (shake * 9));
        }
    }

    public static float ShortageScale(float age)
    {
        float progress = Mathf.InverseLerp(0, 0.35f, age);
        return 1 + 0.12f * Mathf.Sin(Mathf.PI * progress);
    }

    private bool CanChoose() => _current != null && InputAvailable();

    private bool InputAvailable()
    {
        if (_busy || _get?.IsPending == true)
        {
            return false;
        }
        return !_requests.IsInputLocked;
    }

    private void Ask()
    {
        if (CanChoose())
        {
            _confirmationLock = _requests.LockInput();
            _confirmation.SetActive(true);
            RaiseConfirmation();
        }
    }

    // 안내판이 확인창의 버튼을 덮어 클릭을 가져가지 않게 한다. 꺼진 캔버스에는 순서가 적용되지 않아 켠 뒤에 부른다.
    private void RaiseConfirmation()
    {
        if (!_confirmation.TryGetComponent(out Canvas canvas))
        {
            canvas = _confirmation.AddComponent<Canvas>();
            canvas.additionalShaderChannels = canvas.rootCanvas.additionalShaderChannels;
            _confirmation.AddComponent<GraphicRaycaster>();
        }
        canvas.overrideSorting = true;
        canvas.sortingOrder = ConfirmationOrder;
    }

    private void Cancel() => DismissConfirmation();

    public bool DismissConfirmation()
    {
        if (_confirmationLock == null || _releaseAfterInput)
        {
            return false;
        }
        // ESC와 같은 프레임에 들어온 Space가 강화 입력으로 넘어가지 않게 한다.
        _releaseAfterInput = true;
        _confirmation.SetActive(false);
        return true;
    }

    private void LateUpdate()
    {
        // 새 판정은 입력 잠금 해제를 기다리므로 이전 안내의 확인창이 먼저 잠금을 돌려준다.
        bool outdated = _confirmationLock != null && _get?.IsPending == true;
        if (_releaseAfterInput || outdated)
        {
            CloseConfirmation();
        }
    }

    private void CloseConfirmation()
    {
        _releaseAfterInput = false;
        _confirmationLock?.Dispose();
        _confirmationLock = null;
        if (_confirmation != null)
        {
            _confirmation.SetActive(false);
        }
    }

    private void OnApplicationFocus(bool focused)
    {
        if (!focused)
        {
            CloseConfirmation();
        }
    }

    private void Confirm()
    {
        // 포기 요청도 입력 잠금을 검사하므로 확인창의 잠금만 먼저 해제한다.
        if (!_confirmation.activeInHierarchy || _confirmationLock == null)
        {
            return;
        }
        CloseConfirmation();
        if (CanChoose())
        {
            SubmitAsync().Forget();
        }
    }

    private async UniTask SubmitAsync()
    {
        int generation = _generation;
        _busy = true;
        try
        {
            bool accepted = await _abandon.ExecuteAsync();
            if (this == null || generation != _generation)
            {
                return;
            }
            if (accepted)
            {
                Clear();
                Abandoned?.Invoke();
            }
        }
        finally
        {
            if (generation == _generation)
            {
                _busy = false;
            }
        }
    }
}
