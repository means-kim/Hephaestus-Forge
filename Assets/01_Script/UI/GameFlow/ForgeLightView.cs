using UnityEngine;
using UnityEngine.UI;

public class ForgeLightView : MaskableGraphic
{
    private float _pulse;
    private float _age = 1f;
    private float _heat;

    public void Show(float pulse, float age, float heat)
    {
        _pulse = pulse;
        _age = age;
        _heat = heat;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        if (_heat > 0f)
        {
            Glow(mesh, 240f + 240f * _heat, new Color(1f, 0.6f, 0.2f, 0.18f * _heat));
        }
        float flash = Mathf.Pow(1f - _age, 5f);
        if (_pulse > 0f)
        {
            Glow(mesh, 1380f, new Color(1f, 0.68f + _heat * 0.2f, 0.28f, _pulse * 0.24f));
        }
        if (_age >= 1f)
        {
            return;
        }

        Glow(mesh, 330f, new Color(1f, 0.43f, 0.08f, flash * 0.66f));
        Glow(mesh, 124f, new Color(1f, 0.97f, 0.69f, flash));
    }

    private static void Glow(VertexHelper mesh, float radius, Color color)
    {
        const int Segments = 32;
        int center = mesh.currentVertCount;
        mesh.AddVert(Vector3.zero, color, Vector2.zero);
        color.a = 0f;
        for (int i = 0; i <= Segments; i++)
        {
            float angle = 2f * Mathf.PI * i / Segments;
            Vector2 edge = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle) * 0.72f);
            mesh.AddVert(edge * radius, color, Vector2.zero);
            if (i > 0)
            {
                mesh.AddTriangle(center, center + i, center + i + 1);
            }
        }
    }
}
