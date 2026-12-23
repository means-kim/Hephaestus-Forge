using UnityEngine;
using UnityEngine.UI;

// 화면에 처음 필요할 때 한 장만 만들고, 원래 연출의 시계로 프레임을 고른다.
public sealed class ForgeArtLayer
{
    private Image _image;

    public void Draw(RectTransform anchor, GameFeelArtCatalog.Entry entry, float elapsed, float alpha = 1,
        Vector2? size = null)
    {
        Sprite frame = elapsed >= 0 && alpha > 0 ? entry?.FrameAt(elapsed) : null;
        if (frame == null || anchor == null)
        {
            Hide();
            return;
        }

        if (_image == null)
        {
            var layer = new GameObject(entry.Id, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            layer.layer = anchor.gameObject.layer;
            layer.transform.SetParent(anchor, false);
            _image = layer.GetComponent<Image>();
            _image.raycastTarget = false;
        }

        if (_image.sprite != frame)
        {
            _image.sprite = frame;
        }
        Vector2 target = size ?? frame.rect.size;
        if (_image.rectTransform.sizeDelta != target)
        {
            _image.rectTransform.sizeDelta = target;
        }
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
