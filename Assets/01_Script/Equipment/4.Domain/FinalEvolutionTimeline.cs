// 최종 진화 연출의 지난 시간을 구간과 구간 안의 진행률로 바꾼다.
public static class FinalEvolutionTimeline
{
    public const float TotalSeconds = 7;

    // 각 구간이 끝나는 시각(초). 순서는 FinalEvolutionPhase와 같다.
    private static readonly float[] EndSeconds = { 1, 2, 2.5f, 3.5f, 5, 6, TotalSeconds };

    public static (FinalEvolutionPhase Phase, float Progress) Get(float elapsed)
    {
        float start = 0;
        for (int i = 0; i < EndSeconds.Length; i++)
        {
            if (elapsed < EndSeconds[i])
            {
                return ((FinalEvolutionPhase)i, (elapsed - start) / (EndSeconds[i] - start));
            }

            start = EndSeconds[i];
        }

        return (FinalEvolutionPhase.Finished, 1);
    }
}
