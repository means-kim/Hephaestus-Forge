using UnityEngine;
using UnityEngine.UI;

// 오버레이 안에서 발동 슬롯과 모루의 현재 좌표를 잇는다.
public sealed class RelicPathGraphic : MaskableGraphic
{
    private string _id;
    private Vector2 _from;
    private Vector2 _to;
    private float _age;

    public static RelicPathGraphic Create(Transform parent)
    {
        var node = new GameObject("RelicPath", typeof(RectTransform));
        node.layer = parent.gameObject.layer;
        node.transform.SetParent(parent, false);
        var path = node.AddComponent<RelicPathGraphic>();
        path.raycastTarget = false;
        path.rectTransform.anchorMin = Vector2.zero;
        path.rectTransform.anchorMax = Vector2.one;
        path.rectTransform.sizeDelta = Vector2.zero;
        return path;
    }

    public void Draw(string id, Vector3 from, Vector3 to, float age)
    {
        _id = id;
        _from = rectTransform.InverseTransformPoint(from);
        _to = rectTransform.InverseTransformPoint(to);
        _age = age;
        enabled = age < 1;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        Vector2 axis = (_to - _from).normalized;
        Vector2 normal = Vector2.Perpendicular(axis);
        if (_id == "R17")
        {
            Vector2 last = _from;
            for (int i = 1; i <= 12; i++)
            {
                float side = i % 2 == 0 ? -1 : 1;
                Vector2 point = Vector2.Lerp(_from, _to, i / 12f);
                if (i < 12)
                {
                    point += normal * (side * 15 + 7 * Mathf.Sin(i + _age * 35));
                }
                Segment(mesh, last, point, 4, new Color32(134, 227, 255, 255));
                if (i == 5 || i == 8)
                {
                    Vector2 fork = point + normal * side * 48 + axis * 20;
                    Segment(mesh, point, fork, 3, Color.white);
                    Segment(mesh, fork, fork + axis * 44 - normal * side * 8, 2, Color.white);
                }
                last = point;
            }
            return;
        }

        // R19의 두 사슬 끝은 흡수 순간에 갈라진다.
        float split = Mathf.InverseLerp(0.36f, 1, _age);
        for (int i = 0; i < 12; i++)
        {
            float side = i < 6 ? -1 : 1;
            Vector2 center = Vector2.Lerp(_from, _to, (i + 0.5f) / 12);
            center += (side * axis * 82 + Vector2.down * (split * 90) + normal * (i % 3 * 12)) * split;
            Vector2 end = axis * (Vector2.Distance(_from, _to) / 24);
            Vector2 edge = normal * (i % 2 == 0 ? 7 : 3);
            Color tint = new Color32(183, 131, 245, 255);
            for (int sign = -1; sign <= 1; sign += 2)
            {
                Segment(mesh, center - end, center + sign * edge, 3, tint);
                Segment(mesh, center + sign * edge, center + end, 3, tint);
            }
        }
    }

    private void Segment(VertexHelper mesh, Vector2 a, Vector2 b, float width, Color tint)
    {
        tint.a = Mathf.Clamp01((1 - _age) * 3);
        Vector2 offset = Vector2.Perpendicular((b - a).normalized) * (width / 2);
        int start = mesh.currentVertCount;
        mesh.AddVert(a - offset, tint, Vector2.zero);
        mesh.AddVert(a + offset, tint, Vector2.zero);
        mesh.AddVert(b + offset, tint, Vector2.zero);
        mesh.AddVert(b - offset, tint, Vector2.zero);
        mesh.AddTriangle(start, start + 1, start + 2);
        mesh.AddTriangle(start, start + 2, start + 3);
    }
}
