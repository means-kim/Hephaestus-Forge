using System;

// 화면 갱신으로 슬롯이 비워져도 응답에 담긴 원래 유물로 연출한다.
public sealed class RelicEffectCue
{
    public string RelicId { get; private set; }
    public string Message { get; private set; }
    public bool IsProtection { get; private set; }
    public bool Depleted { get; private set; }
    public bool Consumed { get; private set; }

    public static RelicEffectCue ForSlot(RelicActionDto changes, EnhanceProtectionDto protection, int index)
    {
        var removed = Array.Find(changes.Removed ?? Array.Empty<RelicEventDto>(),
            e => e.SlotIndex == index && e.Reason == "depleted");
        var cue = new RelicEffectCue { RelicId = removed?.RelicId, Depleted = removed != null };
        foreach (var entry in changes.Events ?? Array.Empty<RelicEventDto>())
        {
            if (entry.SlotIndex != index || string.IsNullOrEmpty(entry.RelicId))
            {
                continue;
            }

            if (cue.RelicId != null && cue.RelicId != entry.RelicId)
            {
                continue;
            }

            switch (entry.Type)
            {
                case "protect":
                    string type = protection?.RelicId == entry.RelicId ? protection.Type : null;
                    cue.IsProtection = type == "full";
                    cue.Message = type switch
                    {
                        "full" => "파괴 방지!",
                        "drop_nullify" => "하락 방지!",
                        "replace_drop" => "파괴 대체",
                        _ => "보호 발동"
                    };
                    break;
                case "free_enhance":
                    cue.Message ??= "무료 강화";
                    break;
                case "growth":
                    cue.Message ??= "성장";
                    break;
                case "charge":
                    cue.Message ??= "충전";
                    break;
                case "consume":
                    cue.Consumed = true;
                    break;
                default:
                    continue;
            }

            cue.RelicId = entry.RelicId;
        }

        if (cue.Consumed && !cue.Depleted)
        {
            cue.Message ??= "소모";
        }

        return string.IsNullOrEmpty(cue.RelicId) ? null : cue;
    }
}
