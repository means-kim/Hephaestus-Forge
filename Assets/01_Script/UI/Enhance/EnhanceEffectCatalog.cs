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

    [SerializeField] private AudioClip _guaranteedSound;
    [SerializeField] private AudioClip _finalStrike;

    public AudioClip FinalStrike => _finalStrike;

    public AudioClip NextStrike(AudioClip last)
    {
        AudioClip selected = SelectedStrikeSound;
        if (last == null && selected != null)
        {
            return selected;
        }

        AudioClip choice = null;
        int available = 0;
        void Consider(AudioClip clip)
        {
            if (clip == null || clip == last)
            {
                return;
            }

            if (UnityEngine.Random.Range(0, ++available) == 0)
            {
                choice = clip;
            }
        }

        Consider(_strikeSound);
        foreach (AudioClip variant in _strikeVariants ?? Array.Empty<AudioClip>())
        {
            Consider(variant);
        }

        return choice != null ? choice : selected;
    }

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
    [SerializeField] private AudioClip _comboEnd;

    // 보조음은 겹침 조건과 음량이 확정되기 전까지 할당만 한다. 망치 변형과 섞지 않는다.
    [SerializeField] private AudioClip _strikeEdge;
    [SerializeField] private AudioClip _strikeAnvil;
    [SerializeField] private AudioClip _strikeBody;
    [SerializeField] private AudioClip _strikeOvertone;
    [SerializeField] private AudioClip _strikeDivine;
    [SerializeField] private AudioClip _strikeFate;
    [SerializeField] private AudioClip _successBloom;
    [SerializeField] private AudioClip _breakShards;
    [SerializeField] private AudioClip _breakRupture;
    [SerializeField] private AudioClip _comboChain;

    public AudioClip ComboEnd => _comboEnd;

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

    // 편집 도구에서 수정할 때만 재생용 사본을 만든다.
    public EnhanceEffect Get(EnhancePresentationPlan plan)
    {
        var playback = Resolve(plan);
        if (playback.Seconds == playback.Effect.Seconds && playback.Sound == playback.Effect.Sound)
        {
            return playback.Effect;
        }
        return playback.Effect.WithPlayback(playback.Seconds, playback.Sound);
    }

    // 재생 중에는 원본을 바꾸지 않고 시간과 음원만 값으로 전달한다.
    public (EnhanceEffect Effect, float Seconds, AudioClip Sound) Resolve(EnhancePresentationPlan plan)
    {
        EnhanceImpact impact = plan.Impact;
        if (impact == EnhanceImpact.Protection)
        {
            return (_protection, _protection.Seconds, _protection.Sound);
        }

        foreach (EnhanceEffect effect in _results)
        {
            if (effect.Type != plan.ResultType)
            {
                continue;
            }
            float seconds = impact == EnhanceImpact.GreatSuccess ? 0.5f : effect.Seconds;
            bool guaranteed = impact == EnhanceImpact.Guaranteed && _guaranteedSound != null;
            return (effect, seconds, guaranteed ? _guaranteedSound : effect.Sound);
        }
        throw new InvalidOperationException($"강화 연출 누락: {plan.ResultType}");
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

        // 일반 성공과 확정 성공이 같은 행을 공유하므로 원본은 바꾸지 않는다.
        public EnhanceEffect WithPlayback(float seconds, AudioClip clip)
        {
            var copy = (EnhanceEffect)MemberwiseClone();
            copy.Seconds = seconds;
            copy.Sound = clip;
            return copy;
        }
    }
}
