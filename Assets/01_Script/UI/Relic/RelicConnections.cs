using System;

public static class RelicConnections
{
    // 왼쪽 슬롯의 인덱스로 두 슬롯 사이의 선을 식별한다.
    public static bool HasLine(RelicStatSummary summary, int left)
    {
        if (summary == null || left < 0)
        {
            return false;
        }

        var a = Array.Find(summary.Slots, item => item.SlotIndex == left);
        var b = Array.Find(summary.Slots, item => item.SlotIndex == left + 1);
        if (a == null || b == null)
        {
            return false;
        }

        // 증폭량은 다시 계산하지 않고 확정 또는 미리보기 결과를 사용한다.
        if (a.RelicId == "R15")
        {
            return b.RelicId != "R15" && b.Multiplier > 1m;
        }

        return b.RelicId == "R15" && a.Multiplier > 1m;
    }
}
