#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

// 원문 §10의 승인 목록. 새 파일이 생겨도 이 목록 밖의 그림은 자동 수집하지 않는다.
internal sealed class GameFeelArtSource
{
    internal static readonly GameFeelArtSource[] Approved =
    {
        new("FX15_ImpactBurst", 64, 64),
        new("FX16_ImpactRays", 128, 128),
        new("FX17_MetalDust", 8, 8),
        new("FX18_LongSpark", 32, 8),
        new("FX19_CriticalBackdrop", 128, 64),
        new("FX20_FocusLines", 320, 180),
        new("FX21_GoldenCircle", 192, 192),
        new("FX22_MythicCircle", 256, 256),
        new("FX23_GoldenFeather", 24, 24),
        new("FX24_RisingEnergy", 16, 48),
        new("FX25_HadesChain", 128, 32),
        new("FX26_TimeSigil", 128, 128),
        new("FX27_InfinityLoop", 128, 64),
        new("FX28_GoldenSunRays", 128, 128),
        new("FX29_FloatingRocks", 16, 16, 4),
        new("FX30_FallingAsh", 8, 8),
        new("SS05_HammerSparks", 64, 64, 5, 30),
        new("SS06_CriticalBurst", 128, 128, 6, 24),
        new("SS07_CrackSpread", 128, 128, 5, 20),
        new("SS08_Shatter", 128, 128, 8, 24),
        new("SS09_ShieldImpact", 128, 128, 6, 24),
        new("SS10_RankUp", 128, 128, 8, 24),
        new("SS11_PlatinumFlame", 64, 64, 6, 12, loop: true),
        new("SS12_ElectricSpark", 64, 64, 5, 24),
        new("SS13_ForkLightning", 96, 192, 5, 24),
        new("SS14_FireWhirl", 128, 128, 8, 14),
        new("SS15_PhoenixWings", 192, 128, 8, 20),
        new("SS16_CoinSpin", 32, 32, 8, 16, loop: true),
        new("SS17_BookOpen", 288, 148, 8, 16),
        new("SS18_LavaBubble", 32, 32, 6, 10, loop: true),
        new("SS19_Rift", 128, 128, 6, 12),
        new("SS20_SealBreak", 64, 64, 6, 16),
        new("UI25_FinalEnhance", 96, 40),
        new("UI26_ComboFrame", 96, 48),
        new("UI27_ComboLaurel", 128, 64),
        new("UI28_CardBack", 80, 112),
        new("UI29_CompletionSeal", 64, 64),
        new("UI30_GoldenCodex", 256, 320),
        new("UI31_CodexCrest", 128, 128),
        new("UI32_GrowthPlate", 192, 48),
    };

    private readonly string _name;
    private readonly int _width;
    private readonly int _height;
    private readonly int _count;
    private readonly int _fps;
    private readonly bool _loop;

    private GameFeelArtSource(string name, int width, int height, int count = 1, int fps = 0, bool loop = false)
    {
        _name = name;
        _width = width;
        _height = height;
        _count = count;
        _fps = fps;
        _loop = loop;
    }

    internal GameFeelArtCatalog.Entry Read()
    {
        string id = _name.Substring(0, 4);
        bool ui = id.StartsWith("UI", StringComparison.Ordinal);
        string folder = ui ? "UI/Systems" : "VFX";
        string path = $"Assets/03_Sprite/{folder}/{_name}.png";
        var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        Require(texture != null, path);
        var frames = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>()
            .OrderByDescending(s => s.rect.y).ThenBy(s => s.rect.x).ToArray();
        Require(frames.Length == _count, $"분할 수 {frames.Length} / {_count}");
        int columns = id == "SS17" ? 4 : _count;
        int rows = _count / columns;
        Require(texture.width == _width * columns && texture.height == _height * rows, "전체 크기");
        var pivot = new Vector2(_width * 0.5f, id == "SS13" ? 0 : _height * 0.5f);
        for (int i = 0; i < frames.Length; i++)
        {
            var rect = new Rect(i % columns * _width, (rows - 1 - i / columns) * _height, _width, _height);
            Require(frames[i].rect == rect, $"{i + 1}번째 칸 위치와 크기");
            Require(frames[i].pivot == pivot, $"{i + 1}번째 칸 피벗");
            Require(frames[i].pixelsPerUnit == (ui ? 100 : 108), "PPU");
        }

        CheckAlpha(path, frames, texture);
        return new GameFeelArtCatalog.Entry
        {
            Id = id,
            Frames = frames,
            Clip = _count == 1 || id == "FX29" ? null : ReadClip(frames)
        };
    }

    // 임포터의 Read/Write 플래그를 바꾸지 않고 원본 PNG의 각 칸을 검사한다.
    private void CheckAlpha(string path, Sprite[] frames, Texture2D imported)
    {
        var png = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        try
        {
            Require(png.LoadImage(File.ReadAllBytes(path)), "PNG 읽기");
            Require(png.width == imported.width && png.height == imported.height, "원본과 임포트 크기 불일치");
            var pixels = png.GetPixels32();
            foreach (var frame in frames)
            {
                int x = (int)frame.rect.x;
                int y = (int)frame.rect.y;
                int visible = 0;
                for (int row = y; row < y + _height; row++)
                {
                    for (int col = x; col < x + _width; col++)
                    {
                        if (pixels[row * png.width + col].a != 0)
                        {
                            visible++;
                        }
                    }
                }
                Require(visible > 0 && visible < _width * _height, frame.name + " 빈 그림 또는 투명 배경 누락");
            }
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(png);
        }
    }

    private AnimationClip ReadClip(Sprite[] frames)
    {
        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>($"Assets/04_Animation/{_name}.anim");
        Require(clip != null, "클립 누락");
        Require(clip.frameRate == _fps && clip.isLooping == _loop, "속도 또는 반복 설정");
        // 단발 클립의 length에는 마지막 그림을 지우는 빈 키 한 칸도 포함된다.
        float stop = AnimationUtility.GetAnimationClipSettings(clip).stopTime;
        Require(Mathf.Approximately(stop, (float)_count / _fps), "마지막 칸 표시 시간");
        var bindings = AnimationUtility.GetObjectReferenceCurveBindings(clip);
        Require(bindings.Length == 1, "스프라이트 곡선 수");
        var binding = bindings[0];
        Require(binding.type == typeof(SpriteRenderer) && binding.propertyName == "m_Sprite", "스프라이트 곡선");
        var keys = AnimationUtility.GetObjectReferenceCurve(clip, binding);
        Require(keys.Length == frames.Length + (_loop ? 0 : 1), "키 수");
        for (int i = 0; i < keys.Length; i++)
        {
            var expected = i == frames.Length ? null : frames[i];
            Require(keys[i].value == expected, $"키 {i}의 참조와 순서");
            Require(Mathf.Approximately(keys[i].time, (float)i / _fps), $"키 {i}의 시간");
        }
        return clip;
    }

    private void Require(bool valid, string detail)
    {
        if (!valid)
        {
            throw new InvalidDataException($"{_name} — {detail}");
        }
    }
}
#endif
