using UnityEngine;
using UnityEngine.UI;

public class ForgeSparkView : MaskableGraphic
{
    [SerializeField] private Sprite _spark;
    private float _age = 1f;

    public override Texture mainTexture => _spark == null ? base.mainTexture : _spark.texture;

    public void Show(float age)
    {
        if (_age == age)
        {
            return;
        }

        _age = age;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        if (_spark == null || _age >= 1f)
        {
            return;
        }

        Vector4 uv = UnityEngine.Sprites.DataUtility.GetOuterUV(_spark);
        for (int i = 0; i < 18; i++)
        {
            Spark(mesh, i, uv);
        }
    }

    private void Spark(VertexHelper mesh, int index, Vector4 uv)
    {
        // 고정된 초기 속도를 사용해 게임의 난수 상태를 건드리지 않는다.
        float t = _age * (1f + index % 5 * 0.12f);
        if (t >= 1f)
        {
            return;
        }

        float direction = index % 2 == 0 ? -1f : 1f;
        float speed = 260f + index * 71 % 330;
        float lift = 220f + index * 113 % 370;
        Vector2 point = new Vector2(direction * speed * t, lift * t - 380f * t * t);
        Vector2 velocity = new Vector2(direction * speed, lift - 760f * t);
        // FX01의 밝은 머리는 좌하단에 있고 꼬리는 우상단으로 뻗는다.
        Vector2 axis = -velocity.normalized * (20f - t * 14f);
        Vector2 side = Vector2.Perpendicular(axis);
        Color head = new Color(1f, 0.94f - t * 0.5f, 0.43f, 1f - t * t);
        Color end = new Color(1f, 0.34f, 0.04f, head.a * 0.4f);
        int start = mesh.currentVertCount;
        mesh.AddVert(point - axis, head, new Vector2(uv.x, uv.y));
        mesh.AddVert(point + side, head, new Vector2(uv.x, uv.w));
        mesh.AddVert(point + axis, end, new Vector2(uv.z, uv.w));
        mesh.AddVert(point - side, head, new Vector2(uv.z, uv.y));
        mesh.AddTriangle(start, start + 1, start + 2);
        mesh.AddTriangle(start, start + 2, start + 3);
    }
}
