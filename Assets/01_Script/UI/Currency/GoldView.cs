using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 보유 골드와 경고 상태를 표시한다. 늘어날 때는 숫자를 세고 줄어들 때는 바로 바꾼다.
public class GoldView : MonoBehaviour
{
    // 판매 연출 전체 시간(0.2초)에 맞춘다.
    private const float CountSeconds = 0.2f;
    private const float BounceSeconds = 0.15f;
    private const float BounceScale = 0.25f;

    [SerializeField] private TMP_Text _goldText;
    [SerializeField] private Image _icon;
    [SerializeField] private CommonUiCatalog _catalog;
    [SerializeField] private GameObject _warningIcon;

    // 재화 원문 §9.5의 제안 색상. 무료 상태의 골드 글자는 §9.4에 따라 기본 색상이다.
    [SerializeField] private Color _normalColor = new Color32(0xFF, 0xC5, 0x42, 0xFF);
    [SerializeField] private Color _warningColor = new Color32(0xFF, 0x8C, 0x32, 0xFF);
    [SerializeField] private Color _insufficientColor = new Color32(0xF0, 0x32, 0x54, 0xFF);

    private readonly GoldDisplayCounter _counter = new GoldDisplayCounter(CountSeconds);
    private GetCurrencyDisplayUseCase _getCurrencyDisplayUseCase;
    private ShowCurrencyChangesUseCase _showCurrencyChangesUseCase;
    private float _bounceRemaining;
    private Vector3 _rest;
    private CurrencyDisplay _latest;

    private void Awake()
    {
        if (_icon == null)
        {
            return;
        }

        _rest = _icon.transform.localScale;
        if (_catalog != null)
        {
            _catalog.Apply(_icon, CommonUiArt.Gold);
        }
    }

    private void OnEnable()
    {
        if (_latest != null)
        {
            _counter.Snap(_latest.Gold);
            Draw(_latest);
        }
    }

    private void OnDisable() => ResetBounce();

    private void ResetBounce()
    {
        _bounceRemaining = 0;
        if (_icon != null)
        {
            _icon.transform.localScale = _rest;
        }
    }

    public void Initialize(
        GetCurrencyDisplayUseCase getCurrencyDisplayUseCase, ShowCurrencyChangesUseCase showCurrencyChangesUseCase)
    {
        if (_getCurrencyDisplayUseCase == getCurrencyDisplayUseCase)
        {
            // 소비 이벤트만 다시 연결할 때는 잔액, 경고와 진행 중인 카운팅을 유지한다.
            if (_showCurrencyChangesUseCase != showCurrencyChangesUseCase)
            {
                _showCurrencyChangesUseCase.GoldSpent -= Bounce;
                _showCurrencyChangesUseCase = showCurrencyChangesUseCase;
                _showCurrencyChangesUseCase.GoldSpent += Bounce;
            }

            return;
        }

        Unsubscribe();
        if (_latest != null && isActiveAndEnabled)
        {
            ResetBounce();
        }

        _latest = null;
        _counter.Snap(0);
        if (_goldText != null)
        {
            _goldText.text = "";
        }
        if (_warningIcon != null)
        {
            _warningIcon.SetActive(false);
        }

        _getCurrencyDisplayUseCase = getCurrencyDisplayUseCase;
        _showCurrencyChangesUseCase = showCurrencyChangesUseCase;
        _getCurrencyDisplayUseCase.Changed += Show;
        _showCurrencyChangesUseCase.GoldSpent += Bounce;
        if (_getCurrencyDisplayUseCase.TryGetCurrent(out var display))
        {
            Show(display);
        }
    }

    private void Update()
    {
        if (_counter.IsCounting && _goldText != null)
        {
            _counter.Tick(Time.unscaledDeltaTime);
            _goldText.text = GoldFormatter.Format(_counter.Shown);
        }

        if (_bounceRemaining > 0 && _icon != null)
        {
            _bounceRemaining = Mathf.Max(0, _bounceRemaining - Time.unscaledDeltaTime);
            float wave = Mathf.Sin(_bounceRemaining / BounceSeconds * Mathf.PI);
            _icon.transform.localScale = _rest * (1 + (BounceScale * wave));
        }
    }

    private void OnDestroy() => Unsubscribe();

    private void Unsubscribe()
    {
        if (_getCurrencyDisplayUseCase != null)
        {
            _getCurrencyDisplayUseCase.Changed -= Show;
            _showCurrencyChangesUseCase.GoldSpent -= Bounce;
        }
    }

    private void Show(CurrencyDisplay display)
    {
        bool first = _latest == null;
        _latest = display;
        if (first)
        {
            _counter.Snap(display.Gold);
            // 프리팹에서 숨긴 첫 표시만 직접 연다. 이후에는 화면의 표시 상태를 유지한다.
            gameObject.SetActive(true);
        }

        if (!isActiveAndEnabled)
        {
            return;
        }

        _counter.SetBalance(display.Gold);
        Draw(display);
    }

    private void Draw(CurrencyDisplay display)
    {
        if (_warningIcon != null)
        {
            _warningIcon.SetActive(display.GoldState is GoldState.Warning or GoldState.Insufficient);
        }
        if (_goldText == null)
        {
            return;
        }

        _goldText.text = GoldFormatter.Format(_counter.Shown);
        _goldText.color = display.GoldState switch
        {
            GoldState.Warning => _warningColor,
            GoldState.Insufficient => _insufficientColor,
            _ => _normalColor
        };
    }

    private void Bounce()
    {
        if (isActiveAndEnabled && _latest != null)
        {
            _bounceRemaining = BounceSeconds;
        }
    }
}
