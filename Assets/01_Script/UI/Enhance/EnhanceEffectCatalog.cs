using System;
using System.Linq;
using UnityEngine;

// 강화 결과별 연출 값
[CreateAssetMenu(menuName = "Hephaestus Forge/Enhance Effect Catalog")]
public class EnhanceEffectCatalog : ScriptableObject
{
    [SerializeField] private EnhanceEffect[] _results;
    // 파괴나 하락을 막았을 때는 결과 대신 이 연출을 쓴다.
    [SerializeField] private EnhanceEffect _protection;

    [SerializeField] private AudioClip _strikeSound;
    [SerializeField] private AudioClip[] _comboSounds = new AudioClip[4];

    public AudioClip StrikeSound => _strikeSound;

    // 1~4단계에 덧붙이는 공명음
    public AudioClip GetComboSound(int tier)
    {
        return tier > 0 && tier <= _comboSounds.Length ? _comboSounds[tier - 1] : null;
    }

    public EnhanceEffect Get(EnhancePresentationPlan plan)
    {
        return plan.Protection == ProtectionKind.None
            ? _results.First(effect => effect.Type == plan.ResultType)
            : _protection;
    }

#if UNITY_EDITOR
    [ContextMenu("Assign Enhancement Sounds")]
    private void AssignSounds()
    {
        UnityEditor.Undo.RecordObject(this, "Assign Enhancement Sounds");
        LoadEnhancementSounds();
        UnityEditor.EditorUtility.SetDirty(this);
    }

    public void LoadEnhancementSounds()
    {
        // 네 파일과 대상 행을 모두 확인한 뒤 한 번에 반영한다.
        AudioClip hammer = LoadClip("SE01_Hammer_01");
        AudioClip success = LoadClip("SE02_Success");
        AudioClip great = LoadClip("SE04_Great");
        AudioClip broken = LoadClip("SE07_Break");
        EnhanceEffect successEffect = _results.Single(item => item.Type == EnhanceResultType.Success);
        EnhanceEffect greatEffect = _results.Single(item => item.Type == EnhanceResultType.GreatSuccess);
        EnhanceEffect destruction = _results.Single(item => item.Type == EnhanceResultType.Destruction);

        _strikeSound = hammer;
        successEffect.Sound = success;
        greatEffect.Sound = great;
        destruction.Sound = broken;
    }

    private static AudioClip LoadClip(string name)
    {
        string path = $"Assets/05_Audio/SFX/Enhancement/{name}.wav";
        var clip = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        if (clip == null || clip.samples == 0)
        {
            throw new InvalidOperationException($"강화 효과음을 읽을 수 없습니다. {path}");
        }

        return clip;
    }
#endif

    [Serializable]
    public class EnhanceEffect
    {
        public EnhanceResultType Type;
        public Sprite Sprite;
        public Color Color = Color.white;
        public float Scale = 1;
        public float Seconds = 0.3f;
        // 장비가 흔들리는 거리(월드 단위)
        public float Shake;
        public int ParticleCount;
        // 음향 에셋이 없으면 비워 둔다.
        public AudioClip Sound;
    }
}
