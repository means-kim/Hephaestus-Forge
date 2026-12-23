using UnityEngine;

// 소리 묶음의 기본 이득과 음악·환경음 감쇠. Assets/Resources/AudioMixSettings.asset에서 조절한다.
public sealed class AudioMixSettings : ScriptableObject
{
    // 그룹 안의 초기 이득이며 합계 비율이 아니다.
    [Range(0, 1)] public float Master = 0.8f;
    [Range(0, 1)] public float Music = 0.45f;
    [Range(0, 1)] public float Ambience = 0.4f;
    [Range(0, 1)] public float Enhance = 1;
    [Range(0, 1)] public float General = 0.8f;
    [Range(0, 1)] public float Ui = 0.65f;
    [Range(0, 1)] public float Dialogue = 0.7f;
    [Min(0)] public float DuckSeconds = 0.3f;

    // 일시정지 동안 음악과 환경음에 거는 저역 통과 필터
    [Range(10, 22000)] public float PauseCutoffHz = 2200;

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

    public float GainOf(AudioGainGroup group) => group switch
    {
        AudioGainGroup.Music => Music,
        AudioGainGroup.Ambience => Ambience,
        AudioGainGroup.Enhance => Enhance,
        AudioGainGroup.Ui => Ui,
        AudioGainGroup.Dialogue => Dialogue,
        _ => General
    };

    // 에셋이 없는 시험 환경에서는 위 기본값을 쓴다.
    public static AudioMixSettings Load()
    {
        var settings = Resources.Load<AudioMixSettings>(nameof(AudioMixSettings));
        return settings != null ? settings : CreateInstance<AudioMixSettings>();
    }
}
