using UnityEngine;

// 장비 주변에 덧그리는 그림 한 장. 처음 보일 때 한 번 만들고 다시 쓴다.
internal sealed class EquipmentSpriteLayer
{
    private readonly string _name;
    private readonly int _order;
    private SpriteRenderer _renderer;

    public EquipmentSpriteLayer(string name, int order)
    {
        _name = name;
        _order = order;
    }

    // 그릴 그림이 없으면 숨기고 null을 돌려준다.
    public SpriteRenderer Show(Transform parent, Sprite sprite, Color color)
    {
        if (sprite == null || color.a <= 0)
        {
            Hide();
            return null;
        }
        if (_renderer == null)
        {
            var child = new GameObject(_name);
            child.layer = parent.gameObject.layer;
            child.transform.SetParent(parent, false);
            _renderer = child.AddComponent<SpriteRenderer>();
            _renderer.sortingOrder = _order;
        }
        _renderer.sprite = sprite;
        _renderer.color = color;
        _renderer.enabled = true;
        return _renderer;
    }

    public void Hide()
    {
        if (_renderer != null)
        {
            _renderer.enabled = false;
        }
    }
}
