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
    private bool _spent;
    private bool _gold;
    private bool _fly;
    private float _age = Duration;
    private long _delta;

    public CurrencyMotion(Transform parent, Image target, TMP_FontAsset font)
    {
        _target = target;
        _amount = Create<TextMeshProUGUI>(parent, "Change", new Vector2(280, 44));
        _amount.font = font;
        _amount.fontSize = 26;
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
        long delta = change.Current - change.Previous;
        _delta = _age < Arrival ? _delta + delta : delta;
        _amount.text = _delta.ToString("+#,0;-#,0;0");
        _age = 0;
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
        _token.enabled = _fly && t < 1;
        if (_token.enabled)
        {
            _token.rectTransform.position = _target.transform.position;
            _token.rectTransform.anchoredPosition += _gold
                ? new Vector2(132 + 45 * Mathf.Sin(t * Mathf.PI), -92) * (1 - t * t)
                : new Vector2(18 * Mathf.Sin(t * Mathf.PI), -76 * (1 - t));
        }

        _amount.enabled = _spent || t >= 1;
        _amount.rectTransform.position = _target.transform.position;
        _amount.rectTransform.anchoredPosition += new Vector2(_spent ? 540 : 340, (_spent ? -32 : 24) * fade);
        _amount.transform.localScale = Vector3.one * (_spent ? 1 - 0.6f * fade : 1);
        Color color = _gold ? new Color32(255, 197, 66, 255) : new Color32(91, 236, 255, 255);
        color.a = 1 - fade;
        _amount.color = color;
    }

    public void Clear()
    {
        _age = Duration;
        if (_token != null)
        {
            _token.enabled = false;
        }
        if (_amount != null)
        {
            _amount.enabled = false;
            _amount.transform.localScale = Vector3.one;
        }
    }
}
