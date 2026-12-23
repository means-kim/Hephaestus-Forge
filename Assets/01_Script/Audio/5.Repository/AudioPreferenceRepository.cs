using UnityEngine;

// 소리 설정은 계정이 아니라 기기에 저장한다. 저장한 적이 없으면 켜짐이다.
public class AudioPreferenceRepository
{
    private const string KeyPrefix = "audio.enabled.";

    public virtual bool Load(AudioChannel channel) => PlayerPrefs.GetInt(KeyPrefix + channel, 1) != 0;

    public virtual void Save(AudioChannel channel, bool enabled)
    {
        PlayerPrefs.SetInt(KeyPrefix + channel, enabled ? 1 : 0);
        PlayerPrefs.Save();
    }
}
