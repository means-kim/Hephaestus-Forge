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

    private readonly GoldCounter _counter = new GoldCounter(CountSeconds);
    private GetCurrencyDisplayUseCase _getCurrencyDisplayUseCase;
    private ShowCurrencyChangesUseCase _showCurrencyChangesUseCase;
    private float _bounceRemaining;
    private Vector3 _rest;

    private void Awake()
    {
        _rest = _icon.transform.localScale;
        if (_catalog != null)
        {
            _catalog.Apply(_icon, CommonUiArt.Gold);
        }
    }

    private void OnDisable()
    {
        _bounceRemaining = 0;
        _icon.transform.localScale = _rest;
    }

    public void Initialize(
        GetCurrencyDisplayUseCase getCurrencyDisplayUseCase, ShowCurrencyChangesUseCase showCurrencyChangesUseCase)
    {
        _getCurrencyDisplayUseCase = getCurrencyDisplayUseCase;
        _showCurrencyChangesUseCase = showCurrencyChangesUseCase;
        _getCurrencyDisplayUseCase.Changed += Show;
        _showCurrencyChangesUseCase.GoldSpent += Bounce;
    }

    private void Update()
    {
        if (_counter.IsCounting)
        {
            _counter.Tick(Time.unscaledDeltaTime);
            _goldText.text = GoldFormatter.Format(_counter.Shown);
        }

        if (_bounceRemaining > 0)
        {
            _bounceRemaining = Mathf.Max(0, _bounceRemaining - Time.unscaledDeltaTime);
            float wave = Mathf.Sin(_bounceRemaining / BounceSeconds * Mathf.PI);
            _icon.transform.localScale = _rest * (1 + (BounceScale * wave));
        }
    }

    private void OnDestroy()
    {
        if (_getCurrencyDisplayUseCase != null)
        {
            _getCurrencyDisplayUseCase.Changed -= Show;
            _showCurrencyChangesUseCase.GoldSpent -= Bounce;
        }
    }

    private void Show(CurrencyDisplay display)
    {
        // 처음 표시할 때는 0부터 세지 않는다.
        if (gameObject.activeSelf)
        {
            _counter.MoveTo(display.Gold);
        }
        else
        {
            _counter.Jump(display.Gold);
            gameObject.SetActive(true);
        }

        _goldText.text = GoldFormatter.Format(_counter.Shown);
        _goldText.color = display.GoldState switch
        {
            GoldState.Warning => _warningColor,
            GoldState.Insufficient => _insufficientColor,
            _ => _normalColor
        };
        _warningIcon.SetActive(display.GoldState is GoldState.Warning or GoldState.Insufficient);
    }

    private void Bounce()
    {
        _bounceRemaining = BounceSeconds;
    }
}
