// 무료 → 부족 → 주의 → 정상 순서로 골드 상태를 정한다.
public static class GoldStateJudge
{
    public static GoldState Judge(long gold, long cost, bool isFree, int warningMultiplier)
    {
        if (isFree)
        {
            return GoldState.Free;
        }

        if (gold < cost)
        {
            return GoldState.Insufficient;
        }

        return gold < cost * warningMultiplier ? GoldState.Warning : GoldState.Normal;
    }
}
