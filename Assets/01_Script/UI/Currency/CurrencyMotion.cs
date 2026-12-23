using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 잔액 자체는 GoldView와 EtherView만 갱신한다. 늦은 도착이 새 잔액을 덮지 않는다.
internal sealed class CurrencyMotion
{
    private const float Arrival = 0.18f;
    private const float Duration = 0.48f;
    private readonly Image _target;
    private readonly TMP_Text _amount;
    private readonly Image _token;
    private readonly Image _trail;
    private bool _spent;
    private bool _gold;
    private bool _fly;
    private float _age = Duration;
    private long _delta;

    public CurrencyReason Reason { get; private set; }

    public CurrencyMotion(Transform parent, Image target, TMP_FontAsset font, Image trail)
    {
        _target = target;
        _trail = trail;
        _amount = Create<TextMeshProUGUI>(parent, "Change", new Vector2(150, 20));
        _amount.font = font;
        _amount.enableAutoSizing = true;
        _amount.fontSizeMin = 12;
        _amount.fontSizeMax = 20;
        _amount.textWrappingMode = TextWrappingModes.NoWrap;
        _amount.alignment = TextAlignmentOptions.Left;
        _token = Create<Image>(parent, "Reward", new Vector2(32, 32));
        _token.preserveAspect = true;
    }

    private static T Create<T>(Transform parent, string name, Vector2 size) where T : Graphic
    {
        var node = new GameObject(name, typeof(RectTransform));
        node.layer = parent.gameObject.layer;
        node.transform.SetParent(parent, false);
        var graphic = node.AddComponent<T>();
        graphic.raycastTarget = false;
        graphic.rectTransform.sizeDelta = size;
        return graphic;
    }

    public void Play(CurrencyChange change)
    {
        _spent = change.Current < change.Previous;
        _gold = change.Type == CurrencyType.Gold;
        // 환급과 판매는 같은 골드라도 별도 연출이다. 같은 사유의 연속 지급만 합친다.
        if (_age >= Arrival || Reason != change.Reason)
        {
            _age = 0;
            _delta = 0;
            Reason = change.Reason;
        }
        long actual = System.Math.Abs(change.Actual);
        _delta += _spent ? -actual : actual;
        _amount.text = _delta.ToString("+#,0;-#,0;0");
        // 판매 금화는 장비에서 출발하는 SellEffectView가 이미 그린다.
        bool sale = change.Reason is CurrencyReason.EquipmentSale or CurrencyReason.BulkSale or CurrencyReason.AutoSale;
        bool saleCoins = _gold && sale;
        _fly = !_spent && !saleCoins;
        _token.sprite = _target.sprite;
        Tick(0);
    }

    public void Tick(float seconds)
    {
        if (_age >= Duration)
        {
            return;
        }
        _age += seconds;
        if (_age >= Duration || !_target)
        {
            Clear();
            return;
        }

        float t = Mathf.Clamp01(_age / Arrival);
        float fade = Mathf.InverseLerp(_spent ? 0 : Arrival, Duration, _age);
        bool flying = _fly && t < 1;
        _token.enabled = flying && _token.sprite != null;
        if (_trail != null)
        {
            _trail.enabled = _token.enabled && _trail.sprite != null;
        }
        if (_token.enabled)
        {
            _token.rectTransform.position = _target.transform.position;
            _token.rectTransform.anchoredPosition += _gold
                ? new Vector2(132 + 45 * Mathf.Sin(t * Mathf.PI), -92) * (1 - t * t)
                : new Vector2(18 * Mathf.Sin(t * Mathf.PI), -76 * (1 - t));
            if (_trail != null && _trail.enabled)
            {
                _trail.rectTransform.position = _token.rectTransform.position;
                _trail.rectTransform.anchoredPosition += Vector2.down * 18;
            }
        }

        _amount.enabled = _spent || t >= 1;
        _amount.rectTransform.position = _target.transform.position;
        // 4:3에서도 유물 바 왼쪽에 머물도록 각 재화의 환급과 지출을 위아래로 나눈다.
        float offset = 11f + 2f * fade;
        _amount.rectTransform.anchoredPosition += new Vector2(295, _spent ? -offset : offset);
        _amount.transform.localScale = Vector3.one * (_spent ? 1 - 0.6f * fade : 1);
        Color color = _gold ? new Color32(255, 197, 66, 255) : new Color32(91, 236, 255, 255);
        color.a = 1 - fade;
        _amount.color = color;
    }

    public void Clear()
    {
        _age = Duration;
        if (_trail != null)
        {
            _trail.enabled = false;
        }
        if (_token != null)
        {
            _token.enabled = false;
        }
        if (_amount != null)
        {
            _amount.enabled = false;
            _amount.text = "";
            _amount.transform.localScale = Vector3.one;
        }
    }
}
