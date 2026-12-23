using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 신규 전설 세 칸의 공개 시간 안에서만 제단을 물들이고 충격파를 펼친다.
public class ShopBlessingView : MaskableGraphic
{
    private TMP_Text _caption;
    private float _progress;

    public static ShopBlessingView Create(Transform popup, TMP_FontAsset font)
    {
        var wave = new GameObject("Blessing", typeof(RectTransform), typeof(CanvasRenderer)).AddComponent<ShopBlessingView>();
        wave.transform.SetParent(popup, false);
        wave.rectTransform.anchorMin = Vector2.zero;
        wave.rectTransform.anchorMax = Vector2.one;
        wave.rectTransform.sizeDelta = Vector2.zero;
        wave.raycastTarget = false;

        var banner = new GameObject("Banner", typeof(RectTransform)).AddComponent<Image>();
        banner.transform.SetParent(wave.transform, false);
        banner.rectTransform.sizeDelta = new Vector2(760, 132);
        banner.color = new Color(0.13f, 0.06f, 0.02f, 0.94f);
        banner.raycastTarget = false;
        var label = new GameObject("Caption", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
        label.transform.SetParent(banner.transform, false);
        label.rectTransform.sizeDelta = banner.rectTransform.sizeDelta;
        label.font = font;
        label.raycastTarget = false;
        label.alignment = TextAlignmentOptions.Center;
        label.fontSize = 32;
        label.color = new Color(1, 0.86f, 0.45f);
        label.text = "<size=140%><b>신들의 축복!</b></size>\n전설 유물이 제단을 가득 채웠습니다.";
        wave._caption = label;
        return wave;
    }

    public void Draw(float progress)
    {
        _progress = progress;
        _caption.transform.parent.gameObject.SetActive(progress >= 1f / 6f);
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        const int Segments = 64;
        float reach = rectTransform.rect.size.magnitude * 0.52f;
        float radius = reach * Mathf.Clamp01((_progress - 1f / 6f) * 1.4f);
        float fade = Mathf.Clamp01((1f - _progress) * 5f);
        Color gold = new Color(1f, 0.68f, 0.1f, 0.22f * fade);
        Color crest = new Color(1f, 0.91f, 0.46f, 0.8f * fade);
        mesh.AddVert(Vector3.zero, gold, Vector2.zero);
        for (int i = 0; i <= Segments; i++)
        {
            float angle = i * 2f * Mathf.PI / Segments;
            var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            int index = mesh.currentVertCount;
            mesh.AddVert(direction * reach, gold, Vector2.zero);
            mesh.AddVert(direction * radius * 0.8f, Color.clear, Vector2.zero);
            mesh.AddVert(direction * radius, crest, Vector2.zero);
            if (i > 0)
            {
                mesh.AddTriangle(0, index - 3, index);
                mesh.AddTriangle(index - 2, index - 1, index + 1);
                mesh.AddTriangle(index + 1, index - 1, index + 2);
            }
        }
    }
}
