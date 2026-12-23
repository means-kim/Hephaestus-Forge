using System.Collections.Generic;

public class BuffEffectPlan
{
    public bool Special { get; }
    public bool CanSkip { get; }
    public int Count { get; }
    public float Start { get; }
    public float Duration { get; }
    public float Total => Start + Duration;
    public float Flight => Total - 0.16f;

    public BuffEffectPlan(int count, bool destroyed, bool special, bool seenNormal, bool seenSpecial)
    {
        Count = count;
        Special = destroyed && special;
        CanSkip = count > 0 && (Special ? seenSpecial : seenNormal);
        Start = destroyed ? (Special ? 1.4f : 0.5f) : 0;
        Duration = count switch
        {
            0 => 0,
            _ when Special => 1.6f,
            1 => 0.3f,
            2 => 0.5f,
            3 => 0.7f,
            _ => 1
        };
    }

    public float Appear(int index)
    {
        return Special ? Start : Start + (index * (Duration - 0.3f) / System.Math.Max(1, Count - 1));
    }

    public static int FindSlot(IReadOnlyList<BuffStateDto> items, BuffEventDto item)
    {
        if (items == null)
        {
            return -1;
        }
        for (int i = 0; i < items.Count; i++)
        {
            var slot = items[i];
            if (slot.SourceId == item.BuffId && slot.InstanceId == item.InstanceId)
            {
                return i;
            }
        }
        return -1;
    }
}
