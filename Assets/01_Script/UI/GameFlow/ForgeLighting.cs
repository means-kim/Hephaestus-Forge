using UnityEngine;

// 단계 판정은 전달받고, 화면의 밝기와 장식만 보간한다.
public readonly struct ForgeLighting
{
    public readonly float Brightness;
    public readonly float Heat;
    public readonly float Pattern;
    public readonly float Silhouettes;

    private ForgeLighting(float brightness, float heat, float pattern, float silhouettes)
    {
        Brightness = brightness;
        Heat = heat;
        Pattern = pattern;
        Silhouettes = silhouettes;
    }

    public static ForgeLighting At(int stage)
    {
        // 초심 탄생 때 불길과 실루엣은 가라앉고 배경의 밝기는 유지한다.
        if (stage == 8)
        {
            return new ForgeLighting(1, 0.15f, 0, 0);
        }
        float heat = Mathf.InverseLerp(1, 7, stage);
        return new ForgeLighting(Mathf.Lerp(0.84f, 1, heat), heat,
            Mathf.InverseLerp(3, 7, stage), Mathf.InverseLerp(5, 7, stage));
    }

    public ForgeLighting FadeTo(ForgeLighting next, float t) => new(
        Mathf.Lerp(Brightness, next.Brightness, t),
        Mathf.Lerp(Heat, next.Heat, t),
        Mathf.Lerp(Pattern, next.Pattern, t),
        Mathf.Lerp(Silhouettes, next.Silhouettes, t));
}
