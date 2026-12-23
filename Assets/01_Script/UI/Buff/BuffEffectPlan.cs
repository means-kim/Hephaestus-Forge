using System.Collections.Generic;

public class BuffEffectPlan
{
    public const float FinalDestructionSeconds = 2f;

    public bool Special { get; }
    public bool CanSkip { get; }
    public int Count { get; }
    public float Start { get; }
    public float Duration { get; }
    public const float SplitSeconds = 0.8f;
    public bool Destroyed { get; }
    public float Total => Start + Duration;
    public float VisualEnd => Destroyed ? System.Math.Max(SplitSeconds, Total) : Total;
    public bool CanSkipAt(float elapsed) => CanSkip && elapsed >= Start;
    public float Flight => Total - 0.16f;

    public BuffEffectPlan(int count, bool destroyed, bool special, bool seenNormal, bool seenSpecial)
    {
        Count = count;
        Destroyed = destroyed;
        Special = destroyed && special;
        CanSkip = count > 0 && (Special ? seenSpecial : seenNormal);
        // 최종 파괴는 공통 타격 1초 뒤 별도 2초다. 무획득이면 축복 없이 파괴만 그린다.
        if (Special)
        {
            Start = count > 0 ? 1.25f : FinalDestructionSeconds;
            Duration = FinalDestructionSeconds - Start;
            return;
        }
        Start = destroyed ? 0.35f : 0;
        Duration = count switch
        {
            0 => 0,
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

    public static bool UsesDecreased(IReadOnlyList<BuffStateDto> previous, BuffStateDto current)
    {
        if (previous == null || !current.RemainingUses.HasValue)
        {
            return false;
        }

        foreach (BuffStateDto old in previous)
        {
            if (old.SourceId == current.SourceId && old.InstanceId == current.InstanceId)
            {
                return old.RemainingUses > current.RemainingUses;
            }
        }

        return false;
    }

    public static float EndDelay(BuffEventDto ending, IReadOnlyList<BuffEventDto> events)
    {
        foreach (BuffEventDto item in events)
        {
            if (item.Type != "consume" || item.BuffId != ending.BuffId)
            {
                continue;
            }

            if (item.InstanceId == ending.InstanceId)
            {
                return 0.24f;
            }
        }

        return 0;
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
