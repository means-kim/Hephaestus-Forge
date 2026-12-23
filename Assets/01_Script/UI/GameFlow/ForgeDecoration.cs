using UnityEngine;
using UnityEngine.UI;

// 배경과 재 연출은 각 화면이 가진 시계로 움직인다. 생성한 그림은 다음 재생에 재사용한다.
internal sealed class ForgeDecoration
{
    private readonly Image[] _images;

    public ForgeDecoration(int count)
    {
        _images = new Image[count];
    }

    public void Hide()
    {
        foreach (var image in _images)
        {
            if (image != null)
            {
                image.enabled = false;
            }
        }
    }

    private void Place(int index, Transform parent, Sprite sprite, Vector2 center, float height, float alpha)
    {
        var image = _images[index];
        if (image == null)
        {
            var child = new GameObject(sprite.name, typeof(RectTransform), typeof(Image));
            child.layer = parent.gameObject.layer;
            image = child.GetComponent<Image>();
            _images[index] = image;
            image.raycastTarget = false;
            image.preserveAspect = true;
            image.rectTransform.SetParent(parent, false);
            image.rectTransform.SetAsFirstSibling();
        }
        image.enabled = true;
        image.sprite = sprite;
        image.color = new Color(1, 1, 1, alpha);
        var half = new Vector2(height * 0.4f, height * 0.5f);
        var rect = image.rectTransform;
        rect.anchorMin = center - half;
        rect.anchorMax = center + half;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    public void DrawSky(Transform parent, int stage, Sprite[] frames, float time)
    {
        if (stage == 6 && frames is { Length: > 0 })
        {
            if (frames[0] == null)
            {
                return;
            }
            Place(0, parent, frames[0], new Vector2(0.875f, 0.644f), 0.068f, 1);
            return;
        }
        if (stage != 7 || frames?.Length != 4)
        {
            return;
        }
        // FX29의 네 칸은 연속 재생하는 시트가 아니라 각각 다른 돌이다.
        for (int i = 0; i < 4; i++)
        {
            if (frames[i] == null)
            {
                continue;
            }
            float angle = time + i * Mathf.PI * 0.5f;
            float x = 0.7f + 0.065f * Mathf.Cos(angle);
            float y = 0.65f + 0.12f * Mathf.Sin(angle) + 0.012f * Mathf.Sin(3 * angle);
            Place(i, parent, frames[i], new Vector2(x, y), 0.038f, 0.95f);
        }
    }

    public void DrawAsh(Transform parent, Sprite sprite, float time)
    {
        if (sprite == null || time < 0)
        {
            return;
        }
        for (int i = 0; i < _images.Length; i++)
        {
            float x = (i + 0.5f) / _images.Length + 0.015f * Mathf.Sin(i + time * 5);
            float y = 0.98f - (i * 7 % 13) * 0.047f - time * (0.35f + 0.05f * (i % 4));
            Place(i, parent, sprite, new Vector2(x, y), 0.014f, Mathf.Clamp01(time * 6));
        }
    }
}
