using UnityEngine;

// 음악과 환경음의 기본 이득과 감쇠. Assets/Resources/AudioMixSettings.asset에서 조절한다.
public sealed class AudioMixSettings : ScriptableObject
{
    // 그룹 안의 초기 이득이며 합계 비율이 아니다.
    [Range(0, 1)] public float Master = 0.8f;
    [Range(0, 1)] public float Music = 0.45f;
    [Range(0, 1)] public float Ambience = 0.4f;
    [Min(0)] public float DuckSeconds = 0.3f;

    public AudioDuckLevel[] Ducks =
    {
        new(AudioDuckCause.Paused, 0.6f, 0),
        new(AudioDuckCause.Shop, 0.5f, 0),
        new(AudioDuckCause.GreatSuccess, 0.35f, 0.3f),
        new(AudioDuckCause.GreatFailure, 0.25f, 0.2f),
        new(AudioDuckCause.Destruction, 0.6f, 0.6f),
        new(AudioDuckCause.Protection, 0.4f, 0.3f),
        new(AudioDuckCause.LegendaryRelic, 0.4f, 0.3f),
        new(AudioDuckCause.Synergy, 0.5f, 0.4f),
        new(AudioDuckCause.Growth, 0.3f, 0.2f)
    };

    // 에셋이 없는 시험 환경에서는 위 기본값을 쓴다.
    public static AudioMixSettings Load()
    {
        var settings = Resources.Load<AudioMixSettings>(nameof(AudioMixSettings));
        return settings != null ? settings : CreateInstance<AudioMixSettings>();
    }
}
