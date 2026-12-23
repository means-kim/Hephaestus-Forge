using System;
using UnityEngine;
using UnityEngine.UI;

// 슬롯이 깨어날 때 준비한 Image를 연출 종료와 취소 후에도 재사용한다.
[Serializable]
public sealed class RelicOverlayBurst
{
    [SerializeField] private Image[] _images = Array.Empty<Image>();
    [SerializeField] private Sprite _spark;
    [SerializeField] private Sprite[] _fragments = Array.Empty<Sprite>();

    internal void Prepare(Image anchor)
    {
        if (_images.Length == 0 && _spark != null)
        {
            _images = CreateImages(anchor, "Relic spark", Count("legendary"), 14);
        }
    }

    internal static Image[] CreateImages(Image anchor, string name, int count, float size)
    {
        var images = new Image[count];
        for (int i = 0; i < count; i++)
        {
            var node = new GameObject(name, typeof(RectTransform));
            node.layer = anchor.gameObject.layer;
            node.transform.SetParent(anchor.transform.parent, false);
            node.transform.SetSiblingIndex(anchor.transform.GetSiblingIndex());
            var image = node.AddComponent<Image>();
            image.enabled = false;
            image.raycastTarget = false;
            image.preserveAspect = true;
            image.rectTransform.sizeDelta = Vector2.one * size;
            images[i] = image;
        }
        return images;
    }

    public static int Count(string grade) => grade switch
    {
        "legendary" => 18,
        "rare" => 12,
        _ => 6
    };

    public static Vector2 Offset(int index, float t, bool fragment)
    {
        float angle = index * 2.4f;
        float speed = 72f + (index % 5 * 13f);
        Vector2 direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
        if (fragment)
        {
            return (direction * speed * t) + (Vector2.up * ((50f * t) - (140f * t * t)));
        }

        return (direction * speed * (1f - ((1f - t) * (1f - t)))) + (Vector2.up * (36f * t));
    }

    public void Draw(Vector3 origin, float t, Color color, string grade, bool fragment, Sprite accent = null)
    {
        int count = Count(grade);
        color.a = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t));
        for (int i = 0; i < _images.Length; i++)
        {
            var image = _images[i];
            if (image == null)
            {
                continue;
            }

            image.enabled = false;
            if (i >= count || color.a <= 0f)
            {
                continue;
            }

            Sprite sprite = accent != null ? accent : _spark;
            if (fragment && _fragments.Length > 0)
            {
                sprite = _fragments[i % _fragments.Length];
            }

            if (sprite == null)
            {
                continue;
            }

            image.raycastTarget = false;
            image.enabled = true;
            image.sprite = sprite;
            image.preserveAspect = true;
            image.color = color;
            var rect = image.rectTransform;
            rect.position = origin;
            rect.anchoredPosition += Offset(i, t, fragment);
            rect.localRotation = Quaternion.Euler(0, 0, (i * 137f) + (t * 240f));
            rect.localScale = Vector3.one * ((0.65f + (i % 3 * 0.25f)) * (1f - (0.5f * t)));
        }
    }

    public void Clear()
    {
        foreach (var image in _images)
        {
            if (image != null)
            {
                image.enabled = false;
                image.raycastTarget = false;
                image.sprite = null;
                image.rectTransform.anchoredPosition = Vector2.zero;
                image.rectTransform.localScale = Vector3.one;
                image.rectTransform.localRotation = Quaternion.identity;
            }
        }
    }
}
