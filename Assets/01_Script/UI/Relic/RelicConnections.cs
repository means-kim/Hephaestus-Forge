using System;

public static class RelicConnections
{
    // 왼쪽 슬롯의 인덱스로 두 슬롯 사이의 선을 식별한다.
    public static bool HasLine(RelicStatSummary summary, int left) => Target(summary, left) != null;

    public static bool IsAffected(RelicStatSummary current, RelicStatSummary preview, int index)
    {
        if (preview == null)
        {
            return false;
        }

        return Changed(current, preview, index - 1) || Changed(current, preview, index);
    }

    private static bool Changed(RelicStatSummary current, RelicStatSummary preview, int left)
    {
        // 수정과 대상이 자리를 맞바꾸면 선의 위치가 같아도 방향이 달라진다.
        var before = Target(current, left);
        var after = Target(preview, left);
        if (before?.RelicId != after?.RelicId)
        {
            return true;
        }

        return before?.SlotIndex != after?.SlotIndex || before?.Multiplier != after?.Multiplier;
    }

    private static UserRelicDto Target(RelicStatSummary summary, int left)
    {
        if (summary == null || left < 0)
        {
            return null;
        }

        var a = Array.Find(summary.Slots, item => item.SlotIndex == left);
        var b = Array.Find(summary.Slots, item => item.SlotIndex == left + 1);
        if (a == null || b == null)
        {
            return null;
        }

        // 증폭량은 다시 계산하지 않고 확정 또는 미리보기 결과를 사용한다.
        if (a.RelicId == "R15")
        {
            return b.RelicId != "R15" && b.Multiplier > 1m ? b : null;
        }

        return b.RelicId == "R15" && a.Multiplier > 1m ? a : null;
    }
}
