using System;
using UnityEngine;
using UnityEngine.UI;

// 카드 뒷면은 상품 위에 겹치는 자식이다. 회전축은 카드 중앙에 둔다.
public class ShopFlipView : MonoBehaviour
{
    [SerializeField] private RectTransform[] _cards = Array.Empty<RectTransform>();
    [SerializeField] private Image[] _backs = Array.Empty<Image>();
    [SerializeField] private Color _mint = new(0.4f, 1f, 0.8f);
    [SerializeField] private Color _blue = new(0.35f, 0.65f, 1f);
    private int[] _order = Array.Empty<int>();
    private Vector3[] _scales;
    private Color[] _colors;
    private bool[] _started;

    private void Awake()
    {
        foreach (var back in _backs)
        {
            if (back != null)
            {
                back.enabled = false;
            }
        }
    }

    internal void Bind(RectTransform[] cards, Image[] backs)
    {
        _cards = cards;
        _backs = backs;
    }

    public void Begin(int[] order, bool free)
    {
        Stop();
        if (!isActiveAndEnabled)
        {
            return;
        }
        _scales ??= new Vector3[_cards.Length];
        _colors ??= new Color[_cards.Length];
        _started ??= new bool[_cards.Length];
        _order = order;
        foreach (int index in order)
        {
            if (!Ready(index))
            {
                continue;
            }
            _scales[index] = _cards[index].localScale;
            _started[index] = true;
            var back = _backs[index];
            _colors[index] = back.color;
            back.raycastTarget = false;
            back.color = free ? _mint : _blue;
            back.enabled = true;
        }
    }

    private bool Ready(int index)
    {
        if (index < 0 || index >= Math.Min(_cards.Length, _backs.Length))
        {
            return false;
        }
        return _cards[index] != null && _backs[index] != null && _backs[index].sprite != null;
    }

    public void Draw(float progress)
    {
        for (int i = 0; i < _order.Length; i++)
        {
            int index = _order[i];
            if (!Ready(index) || !_started[index])
            {
                continue;
            }
            float t = Mathf.Clamp01(progress * _order.Length - i);
            var scale = _scales[index];
            scale.x *= Mathf.Abs(Mathf.Cos(Mathf.PI * t));
            _cards[index].localScale = scale;
            _backs[index].enabled = t < 0.5f;
        }
    }

    public void Stop()
    {
        foreach (int index in _order)
        {
            if (index < 0 || index >= _started.Length || !_started[index])
            {
                continue;
            }
            _started[index] = false;
            if (_cards[index] != null)
            {
                _cards[index].localScale = _scales[index];
            }
            if (_backs[index] != null)
            {
                _backs[index].color = _colors[index];
                _backs[index].enabled = false;
            }
        }
        _order = Array.Empty<int>();
    }

    private void OnDisable() => Stop();
}
