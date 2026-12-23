using UnityEngine;
using UnityEngine.UI;

// 도감 수집률을 어두운 바탕 위의 가로 막대로 표시한다.
internal sealed class CodexProgressGauge
{
    private readonly Image _fill;

    public CodexProgressGauge(Transform parent, Sprite sprite, Vector2 size, Vector2 position)
    {
        var track = Create(parent, "ProgressTrack", sprite, size, position);
        track.color = new Color(0.2f, 0.16f, 0.14f);
        _fill = Create(parent, "ProgressFill", sprite, size, position);
        _fill.type = Image.Type.Filled;
        _fill.fillMethod = Image.FillMethod.Horizontal;
        _fill.fillAmount = 0;
    }

    public void Show(int percent) => _fill.fillAmount = percent / 100f;

    private static Image Create(Transform parent, string name, Sprite sprite, Vector2 size, Vector2 position)
    {
        var image = CodexArt.Layer(parent, name, size, position);
        image.preserveAspect = false;
        image.sprite = sprite;
        return image;
    }
}
