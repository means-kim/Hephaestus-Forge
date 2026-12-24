using UnityEngine;

internal static class GameFeelShader
{
    // 빌드에서 원래 셰이더 대신 오류 셰이더가 들어와도 원본 그림을 덮지 않는다.
    public static bool Supports(Shader shader, string mask, string property)
    {
        return shader != null && shader.isSupported
            && shader.FindPropertyIndex(mask) >= 0 && shader.FindPropertyIndex(property) >= 0;
    }

    public static bool HasMask(Material material, string property)
    {
        return material != null && Supports(material.shader, "_MaskTex", property)
            && material.GetTexture("_MaskTex") != null;
    }
}
