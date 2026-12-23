using UnityEngine;
using UnityEngine.UI;

// 기존 시간표에 맞춰 화면마다 한 번 만든 Image를 재사용한다.
internal sealed class GameFeelLayer
{
    private Image _image;

    public void Show(GameFeelArtCatalog art, string id, Transform parent, float seconds,
        Vector2 center, Vector2 size, float alpha = 1)
    {
        var sprite = art == null || parent == null || seconds < 0 || alpha <= 0
            ? null : art.Find(id)?.FrameAt(seconds);
        if (sprite == null)
        {
            Hide();
            return;
        }
        if (_image == null)
        {
            var child = new GameObject(id, typeof(RectTransform), typeof(Image));
            child.layer = parent.gameObject.layer;
            _image = child.GetComponent<Image>();
            _image.raycastTarget = false;
            _image.preserveAspect = true;
            var rect = _image.rectTransform;
            rect.SetParent(parent, false);
            rect.anchorMin = center - size * 0.5f;
            rect.anchorMax = center + size * 0.5f;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }
        _image.sprite = sprite;
        _image.color = new Color(1, 1, 1, alpha);
        _image.enabled = true;
    }

    public void Hide()
    {
        if (_image != null)
        {
            _image.enabled = false;
        }
    }
}
