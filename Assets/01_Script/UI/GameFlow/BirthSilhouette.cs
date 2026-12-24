using UnityEngine;
using UnityEngine.UI;

// 초심(E01) 위의 흰 실루엣을 MK06 순서로 가장자리부터 지운다. 아래의 검 그림은 바꾸지 않는다.
public sealed class BirthSilhouette
{
    private const float AppearStart = 4;
    private const float DissolveStart = 4.8f;
    private const float DissolveEnd = 5.3f;
    private static readonly float[] Thresholds = { 0, 64, 128, 192, 255 };

    private Image _image;
    private Material _material;

    // 0은 전부 남은 상태, 1은 모두 지워진 상태다.
    public static float Threshold(float t)
    {
        int step = Mathf.FloorToInt(Mathf.InverseLerp(DissolveStart, DissolveEnd, t) * 4);
        return Thresholds[step] / 255;
    }

    public void Draw(Image sword, Material dissolve, float t)
    {
        float threshold = Threshold(t);
        float alpha = threshold < 1 ? Mathf.InverseLerp(AppearStart, DissolveStart, t) : 0;
        if (alpha <= 0 || sword == null || sword.sprite == null || !GameFeelShader.HasMask(dissolve, "_Threshold"))
        {
            Hide();
            return;
        }
        if (_image == null)
        {
            Create(sword, dissolve);
        }
        _image.sprite = sword.sprite;
        _image.color = new Color(1, 1, 1, alpha);
        _material.SetFloat("_Threshold", threshold);
        _image.enabled = true;
    }

    private void Create(Image sword, Material dissolve)
    {
        var child = new GameObject("MK06", typeof(RectTransform), typeof(Image));
        child.layer = sword.gameObject.layer;
        _image = child.GetComponent<Image>();
        _image.raycastTarget = false;
        _image.preserveAspect = sword.preserveAspect;
        var rect = _image.rectTransform;
        rect.SetParent(sword.transform, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        // 임계값이 원본 머티리얼 에셋에 저장되지 않게 복사본을 쓴다.
        _material = new Material(dissolve);
        _image.material = _material;
    }

    private void Hide()
    {
        if (_image != null)
        {
            _image.enabled = false;
        }
    }

    public void Release()
    {
        if (_material != null)
        {
            Object.Destroy(_material);
        }
    }
}
