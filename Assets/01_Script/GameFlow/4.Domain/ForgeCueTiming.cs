using System;

// 대장간 단발 환경음의 간격. 청취 확인 뒤 이 초깃값만 조절한다.
[Serializable]
public class ForgeCueTiming
{
    // 연타 몇 회마다 풀무를 울릴지
    public int BellowsStrikes = 8;

    // 마지막 타격에서 식는 금속까지의 조용한 시간(초). 이보다 늦은 타격은 새 연타로 센다.
    public float CoolDelay = 1.5f;

    public float EmberMin = 5;
    public float EmberMax = 12;
    public float ChainMin = 15;
    public float ChainMax = 30;
}
