using UnityEngine;

// 현재 등급의 검신 흐름(MK05)과 영웅의 상승 에너지(FX24)를 장비 위에 겹쳐 그린다.
public sealed class EquipmentAuraArt
{
    private const float FlowSpeed = 0.6f;
    private const float RiseSeconds = 1.6f;
    private static readonly float[] RiseX = { -0.42f, 0.42f, -0.28f, 0.28f };

    private readonly EquipmentSpriteLayer _flow = new("MK05", 1);
    private readonly EquipmentSpriteLayer[] _rises =
    {
        new("FX24", 2), new("FX24", 2), new("FX24", 2), new("FX24", 2)
    };
    private MaterialPropertyBlock _block;
    private Material _flowMaterial;
    private Vector2 _flowOffset;
    private Sprite _riseSprite;

    public void Equip(EquipmentVisualCatalog catalog, EquipmentVisualCatalog.EquipmentVisual visual,
        EquipmentGrade grade, bool glow)
    {
        Hide();
        _flowMaterial = glow && GameFeelShader.HasMask(catalog.FlowMaterial, "_FlowOffset")
            ? catalog.FlowMaterial : null;
        _flowOffset = visual == null ? Vector2.zero : visual.FlowOffset;
        _riseSprite = grade == EquipmentGrade.Epic ? catalog.FindEffect("FX24") : null;
    }

    // intensity는 팝업이 열렸을 때 장비 움직임과 함께 낮아진다.
    public void Draw(SpriteRenderer body, Color grade, float seconds, float intensity)
    {
        DrawFlow(body, grade, seconds, intensity);
        for (int i = 0; i < _rises.Length; i++)
        {
            (Vector2 position, float alpha) = Rise(seconds, i);
            var renderer = _rises[i].Show(body.transform, _riseSprite, new Color(1, 1, 1, alpha * intensity));
            if (renderer != null)
            {
                renderer.transform.localPosition = position;
            }
        }
    }

    private void DrawFlow(SpriteRenderer body, Color grade, float seconds, float intensity)
    {
        var renderer = _flow.Show(body.transform, _flowMaterial == null ? null : body.sprite, Color.white);
        if (renderer == null)
        {
            return;
        }

        renderer.sharedMaterial = _flowMaterial;
        // 등급색을 흰빛에 섞어 전설의 금색은 백금색으로 흐른다.
        Color color = Color.Lerp(grade, Color.white, 0.5f);
        color.a = Mathf.Lerp(0.4f, 1, grade.a) * intensity;
        Vector2 offset = _flowOffset / body.sprite.rect.size;
        _block ??= new MaterialPropertyBlock();
        renderer.GetPropertyBlock(_block);
        _block.SetColor("_FlowColor", color);
        _block.SetVector("_FlowOffset", new Vector4(offset.x, offset.y, Mathf.Repeat(seconds * FlowSpeed, 1), 0));
        renderer.SetPropertyBlock(_block);
    }

    // 네 갈래가 1/4주기씩 어긋나 검 양옆을 오른다. 위아래 끝에서는 투명하다.
    public static (Vector2 Position, float Alpha) Rise(float seconds, int index)
    {
        float phase = Mathf.Repeat(seconds / RiseSeconds + index * 0.25f, 1);
        return (new Vector2(RiseX[index], Mathf.Lerp(-0.5f, 0.4f, phase)), Mathf.Sin(phase * Mathf.PI));
    }

    public void Hide()
    {
        _flow.Hide();
        foreach (var rise in _rises)
        {
            rise.Hide();
        }
    }
}
