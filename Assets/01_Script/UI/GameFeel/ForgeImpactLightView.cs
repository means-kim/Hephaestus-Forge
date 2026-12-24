using UnityEngine;
using UnityEngine.UI;

// SH08은 일반 타격의 잔광 시계를 공유한다. 원본 그림과 회전축을 변경하지 않는다.
public sealed class ForgeImpactLightView : MonoBehaviour
{
    [SerializeField] private Image _anvil;
    [SerializeField] private Image _hammer;
    [SerializeField] private Texture2D _anvilMask;
    [SerializeField] private Texture2D _hammerMask;
    [SerializeField] private Shader _shader;

    private RawImage _glyph;
    private RawImage _heat;
    private Material _glyphMaterial;
    private Material _heatMaterial;

    private void Awake()
    {
        _glyph = CreateLayer(_anvil, _anvilMask, "MK01", out _glyphMaterial);
        _heat = CreateLayer(_hammer, _hammerMask, "MK02", out _heatMaterial);
    }

    private RawImage CreateLayer(Image source, Texture2D mask, string id, out Material material)
    {
        material = null;
        if (source == null || source.sprite == null || mask == null
            || !GameFeelShader.Supports(_shader, "_ShapeTex", "_ShapeUV"))
        {
            return null;
        }

        var node = new GameObject(id, typeof(RectTransform), typeof(RawImage));
        node.layer = source.gameObject.layer;
        var layer = node.GetComponent<RawImage>();
        layer.enabled = false;
        layer.raycastTarget = false;
        var rect = layer.rectTransform;
        rect.SetParent(source.rectTransform, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;

        // 마스크는 독립 선형 텍스처다. 아틀라스에 들어간 원본의 알파만 해당 영역에서 읽는다.
        layer.texture = mask;
        material = new Material(_shader);
        material.SetTexture("_ShapeTex", source.sprite.texture);
        material.SetVector("_ShapeUV", UnityEngine.Sprites.DataUtility.GetOuterUV(source.sprite));
        layer.material = material;
        return layer;
    }

    public void Draw(float fade)
    {
        float strength = isActiveAndEnabled ? Mathf.Clamp01(fade) : 0f;
        Show(_glyph, _anvil, new Color(1f, 0.65f, 0.2f, strength));
        Show(_heat, _hammer, new Color(1f, 0.4f, 0.1f, strength));
    }

    private static void Show(RawImage layer, Image source, Color color)
    {
        if (layer == null)
        {
            return;
        }
        layer.enabled = color.a > 0 && source != null && source.isActiveAndEnabled;
        if (layer.enabled)
        {
            color.a *= source.color.a;
            layer.color = color;
        }
    }

    private void OnDisable() => Draw(0);

    private void OnDestroy()
    {
        Release(_glyphMaterial);
        Release(_heatMaterial);
        if (_glyph != null)
        {
            Release(_glyph.gameObject);
        }
        if (_heat != null)
        {
            Release(_heat.gameObject);
        }
    }

    private static void Release(Object target)
    {
        if (target == null)
        {
            return;
        }
        if (Application.isPlaying)
        {
            Destroy(target);
        }
        else
        {
            DestroyImmediate(target);
        }
    }
}
