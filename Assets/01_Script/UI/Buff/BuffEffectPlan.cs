using System.Collections.Generic;
using System.Linq;

public class BuffEffectPlan
{
    public const float FinalDestructionSeconds = 2f;
    private const float RevealSeconds = 0.28f;

    public bool Special { get; }
    // 최종 파괴의 동시 획득은 BuffDestructionView에서 축복음 한 번으로 알린다.
    public bool PlayIndividualAwardSound => Count > 0 && !Special;
    public bool CanSkip { get; }
    public int Count { get; }
    public float Start { get; }
    public float Duration { get; }
    public const float SplitSeconds = 0.8f;
    public bool Destroyed { get; }
    public bool HasInheritance { get; }
    public float Total => Start + Duration;
    public float VisualEnd => Destroyed ? System.Math.Max(SplitSeconds, Total) : Total;
    public bool CanSkipAt(float elapsed) => CanSkip && elapsed >= Start;
    public float Flight => Total - 0.16f;

    // 한 파괴 안에서 같은 지급만 걸러낸다. 종류가 같거나 식별자가 없는 지급은 합치지 않는다.
    public static void AddAward(List<BuffEventDto> awards, BuffEventDto item)
    {
        if (item.InstanceId is System.Guid id && id != System.Guid.Empty)
        {
            foreach (var award in awards)
            {
                if (award.InstanceId == id)
                {
                    return;
                }
            }
        }
        awards.Add(item);
    }

    // 축복을 건너뛰어도 공개 구간은 그대로다. 활성 장비 복귀까지 한 번만 열린다.
    public float ReplacementProgress(float elapsed)
    {
        if (!Destroyed)
        {
            return 0;
        }
        return System.Math.Clamp((elapsed - (Total - RevealSeconds)) / RevealSeconds, 0f, 1f);
    }

    // S05의 네 선행 효과를 검 공개 직전까지 겹쳐 그린다. 마지막 실루엣은 기존 새 검 한 장을 쓴다.
    public float RebirthElapsed(int stage, float elapsed) => elapsed - stage * 0.17f * (Total - RevealSeconds);

    public float RebirthAlpha(int stage, float elapsed)
    {
        if (!HasInheritance || stage is < 0 or > 3)
        {
            return 0;
        }

        float age = RebirthElapsed(stage, elapsed) / (Total - RevealSeconds);
        float rise = System.Math.Clamp(age / 0.12f, 0f, 1f);
        float fall = System.Math.Clamp((age - 0.21f) / 0.11f, 0f, 1f);
        return rise * (1 - fall);
    }

    public BuffEffectPlan(int count, bool destroyed, bool special, bool seenNormal, bool seenSpecial,
        bool hasInheritance = false)
    {
        Count = count;
        Destroyed = destroyed;
        HasInheritance = destroyed && hasInheritance;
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

    // 시간이 다 된 버프는 서버 응답 없이 사라진다. 사라진 시간형 버프를 종료 이벤트로 바꾼다.
    public static BuffEventDto TimerEnd(IReadOnlyList<BuffStateDto> before, IReadOnlyList<BuffStateDto> after)
    {
        foreach (BuffStateDto item in before)
        {
            if (!item.DurationMs.HasValue)
            {
                continue;
            }

            var ending = new BuffEventDto
            {
                Type = "end",
                BuffId = item.SourceId,
                InstanceId = item.InstanceId,
                Level = item.Level ?? 1
            };
            return FindSlot(after, ending) < 0 ? ending : null;
        }

        return null;
    }

    // 동시에 나오는 축복은 도착할 칸 순서로 늘어놓아 날아가는 길이 엇갈리지 않게 한다.
    public static void OrderBySlot(List<BuffEventDto> awards, IReadOnlyList<BuffStateDto> slots)
    {
        var ordered = awards.OrderBy(award => (uint)FindSlot(slots, award)).ToList();
        awards.Clear();
        awards.AddRange(ordered);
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
