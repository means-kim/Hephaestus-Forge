using System;

// 원래 음량에서 줄이는 비율. 0.4면 60%가 남는다.
[Serializable]
public sealed class AudioDuckLevel
{
    public AudioDuckCause Cause;
    public float MusicCut;
    public float AmbienceCut;

    public AudioDuckLevel(AudioDuckCause cause, float musicCut, float ambienceCut)
    {
        Cause = cause;
        MusicCut = musicCut;
        AmbienceCut = ambienceCut;
    }
}
