using System;
using UnityEngine;
using UnityEngine.UI;

internal static class CodexArt
{
    public static Sprite[] Frames(GameFeelArtCatalog catalog, string id, int count)
    {
        var frames = catalog.Find(id)?.Frames;
        if (frames == null || frames.Length != count)
        {
            return null;
        }
        return Array.Exists(frames, frame => frame == null) ? null : frames;
    }

    public static Image Layer(Transform parent, string id, Vector2 size, Vector2 position)
    {
        var node = new GameObject(id, typeof(RectTransform));
        node.transform.SetParent(parent, false);
        var image = node.AddComponent<Image>();
        image.rectTransform.sizeDelta = size;
        image.rectTransform.anchoredPosition = position;
        image.raycastTarget = false;
        image.preserveAspect = true;
        return image;
    }

    public static void Apply(GameObject target, Sprite sprite)
    {
        if (target != null && sprite != null && target.TryGetComponent<Image>(out var image))
        {
            image.sprite = sprite;
            image.preserveAspect = true;
            image.color = Color.white;
        }
    }
}
