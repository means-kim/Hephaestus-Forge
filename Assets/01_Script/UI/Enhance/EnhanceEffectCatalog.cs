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

    public EnhanceEffect Get(EnhancePresentationPlan plan)
    {
        return plan.Protection == ProtectionKind.None
            ? _results.First(effect => effect.Type == plan.ResultType)
            : _protection;
    }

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
