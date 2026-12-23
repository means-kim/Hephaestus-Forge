using System;

// 음원 ID로 이득 묶음을 정한다. 강화는 SE01~11과 SE32, UI는 SE12~14, 나머지 효과음은 일반이다.
public static class AudioGainRule
{
    public static AudioGainGroup FromClip(string clipName)
    {
        switch (AudioChannelRule.FromClip(clipName))
        {
            case AudioChannel.Music:
                return AudioGainGroup.Music;
            case AudioChannel.Ambience:
                return AudioGainGroup.Ambience;
        }
        if (clipName == null)
        {
            return AudioGainGroup.General;
        }
        if (clipName.StartsWith("VO", StringComparison.Ordinal))
        {
            return AudioGainGroup.Dialogue;
        }
        return FromEffect(clipName);
    }

    private static AudioGainGroup FromEffect(string clipName)
    {
        if (clipName.Length < 4 || !int.TryParse(clipName.Substring(2, 2), out int id))
        {
            return AudioGainGroup.General;
        }
        return id switch
        {
            <= 11 or 32 => AudioGainGroup.Enhance,
            <= 14 => AudioGainGroup.Ui,
            _ => AudioGainGroup.General
        };
    }
}
