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

    private enum HammerClip
    {
        Hammer01,
        Hammer02,
        Hammer03,
        Hammer04,
        Hammer05
    }

    [SerializeField] private AudioClip _strikeSound;
    [SerializeField] private AudioClip[] _strikeVariants = new AudioClip[4];
    [SerializeField] private HammerClip _hammer;
    [SerializeField] private AudioClip _swingSound;
    [SerializeField] private AudioClip[] _comboSounds = new AudioClip[ComboTier.Platinum];
    [SerializeField] private AudioClip _comboEntry;

    public AudioClip StrikeSound => _strikeSound;

    public AudioClip SwingSound => _swingSound;

    // 변형음은 인스펙터에서 선택한다. 이전 카탈로그와 비어 있는 칸은 기본음을 쓴다.
    public AudioClip SelectedStrikeSound
    {
        get
        {
            int index = (int)_hammer - 1;
            if (index < 0 || index >= (_strikeVariants?.Length ?? 0))
            {
                return _strikeSound;
            }

            AudioClip variant = _strikeVariants[index];
            return variant != null ? variant : _strikeSound;
        }
    }

    // 기존 카탈로그에 없는 구간은 공통 SE10을 사용한다.
    public AudioClip GetComboSound(int tier)
    {
        if (tier <= 0 || tier > ComboTier.Platinum)
        {
            return null;
        }

        AudioClip clip = tier <= (_comboSounds?.Length ?? 0) ? _comboSounds[tier - 1] : null;
        return clip != null ? clip : _comboEntry;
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

        var variants = new AudioClip[4];
        for (int i = 0; i < variants.Length; i++)
        {
            variants[i] = LoadClip($"SE01_Hammer_{i + 2:00}", optional: true);
        }

        _swingSound = LoadClip("SE32_Swing", optional: true);
        _strikeVariants = variants;
        _strikeSound = hammer;
        successEffect.Sound = success;
        greatEffect.Sound = great;
        destruction.Sound = broken;
    }

    private static AudioClip LoadClip(string name, bool optional = false)
    {
        string path = $"Assets/05_Audio/SFX/Enhancement/{name}.wav";
        var clip = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        if (clip == null || clip.samples == 0)
        {
            if (optional)
            {
                return null;
            }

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
