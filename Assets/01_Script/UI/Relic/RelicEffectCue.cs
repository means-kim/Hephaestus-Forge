using System;

// 화면 갱신으로 슬롯이 비워져도 응답에 담긴 원래 유물로 연출한다.
public sealed class RelicEffectCue
{
    public string RelicId { get; private set; }
    public string Message { get; private set; }
    public bool IsProtection { get; private set; }
    public bool Depleted { get; private set; }
    public bool Consumed { get; private set; }

    public bool Charging { get; private set; }
    public bool Full { get; private set; }
    public bool Absorbs { get; private set; }
    public bool BreaksChain => RelicId == "R19" && Absorbs;
    public bool ShowsShield => Absorbs && !BreaksChain;
    public bool IsChargingOnly => Charging && !Releases;
    private bool Releases => Absorbs || Consumed;
    public int Priority => Absorbs ? 0 : RelicId is "R17" or "R18" or "R19" or "R20" ? 1 : 2;

    // 공통 보호음은 슬롯 음성을 쓰지 않는다. 마지막 횟수에는 그 뒤의 균열음만 배정한다.
    public bool CanPlaySound(bool resultOwnsProtectionSound, int voices)
    {
        return voices < 2 && (Depleted || !Absorbs || !resultOwnsProtectionSound);
    }

    public string ActionText(int appliedDelta, bool showConsumption)
    {
        // 계약의 단계 하락과 충전 소모를 두 번의 하락처럼 표시하지 않는다.
        if (BreaksChain)
        {
            return $"하락 {appliedDelta}";
        }
        return showConsumption && Consumed ? Message + "  −1" : Message;
    }

    private static bool MatchesProtection(EnhanceProtectionDto protection, string id, int index)
    {
        if (protection?.RelicId != id || string.IsNullOrEmpty(id))
        {
            return false;
        }
        if (protection.SlotIndex.HasValue && protection.SlotIndex != index)
        {
            return false;
        }
        return id switch
        {
            "R11" or "R18" => protection.Type == "full",
            "R19" => protection.Type == "replace_drop",
            "R16" => protection.Type == "drop_nullify",
            _ => false
        };
    }

    private static bool IsFull(UserRelicDto change, UserRelicDto slot)
    {
        if (change == null)
        {
            return false;
        }

        // changed에는 충전 결과만 있고 증폭을 반영한 상한은 장착 슬롯에 있다.
        int? limit = change.MaxCharges;
        if (limit == null && slot?.SlotIndex == change.SlotIndex)
        {
            if (slot.RelicId == change.RelicId && slot.InstanceId == change.InstanceId)
            {
                limit = slot.MaxCharges;
            }
        }
        return limit is > 0 && change.CurrentCharges == limit;
    }

    public static RelicEffectCue ForSlot(RelicActionDto changes, EnhanceProtectionDto protection, int index,
        UserRelicDto slot = null)
    {
        if (changes == null)
        {
            return null;
        }
        var removed = Array.Find(changes.Removed ?? Array.Empty<RelicEventDto>(),
            e => e?.SlotIndex == index && e.Reason == "depleted");
        if (removed?.RelicId == "R11" && !MatchesProtection(protection, "R11", index))
        {
            removed = null;
        }
        var cue = new RelicEffectCue { RelicId = removed?.RelicId, Depleted = removed != null };
        foreach (var entry in changes.Events ?? Array.Empty<RelicEventDto>())
        {
            if (entry?.SlotIndex != index || string.IsNullOrEmpty(entry.RelicId))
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
                    if (!MatchesProtection(protection, entry.RelicId, index))
                    {
                        continue;
                    }
                    string type = protection.Type;
                    cue.Absorbs = type is "full" or "replace_drop" or "drop_nullify";
                    cue.IsProtection = type == "full";
                    cue.Message = type switch
                    {
                        "full" => "파괴 방지!",
                        "drop_nullify" => "하락 방지!",
                        "replace_drop" => "파괴 대체",
                        _ => "보호 발동"
                    };
                    break;
                case "trigger":
                    cue.Message ??= "발동";
                    break;
                case "free_enhance":
                    cue.Message ??= "무료 강화";
                    break;
                case "growth":
                    cue.Message ??= "성장";
                    break;
                case "charge":
                    cue.Charging = true;
                    var state = Array.Find(changes.Changed ?? Array.Empty<UserRelicDto>(),
                        x => x?.SlotIndex == index && x.RelicId == entry.RelicId);
                    cue.Full = IsFull(state, slot);
                    cue.Message ??= cue.Full ? "충전 완료" : "충전";
                    break;
                case "consume":
                    if (entry.RelicId is "R11" or "R18" or "R19" && !MatchesProtection(protection, entry.RelicId, index))
                    {
                        continue;
                    }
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
