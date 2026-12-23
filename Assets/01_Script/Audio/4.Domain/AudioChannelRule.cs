using System;

// 음원 ID의 앞 글자로 묶음을 정한다. MU는 음악, AM은 환경음, SE·VO와 이름 없는 소스는 효과음이다.
public static class AudioChannelRule
{
    public static AudioChannel FromClip(string clipName)
    {
        if (clipName == null)
        {
            return AudioChannel.Effects;
        }
        if (clipName.StartsWith("MU", StringComparison.Ordinal))
        {
            return AudioChannel.Music;
        }
        return clipName.StartsWith("AM", StringComparison.Ordinal) ? AudioChannel.Ambience : AudioChannel.Effects;
    }
}
