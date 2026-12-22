// 유물의 추가 에테르는 기본 에테르를 받는 단계에만 더한다.
public static class EtherRewardCalculator
{
    public static int Calculate(int baseReward, int extraEther)
    {
        return baseReward > 0 ? baseReward + extraEther : 0;
    }
}
