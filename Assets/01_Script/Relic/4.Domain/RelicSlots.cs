using System;
using System.Linq;

public class RelicSlots
{
    private readonly UserRelicDto[] _slots;
    private readonly RelicConfigDto _config;
    private readonly RelicEffectDto[] _effects;

    public RelicSlots(UserRelicDto[] slots, BalanceRuleSet rules)
    {
        _config = rules.Get<RelicConfigDto>("relic", "relic_config");
        _effects = rules.GetAll("relic", "relic_effects").Select(BalanceRuleSet.Read<RelicEffectDto>).ToArray();
        _slots = slots;
        foreach (var item in slots)
        {
            ValidateSlot(item.SlotIndex);
        }

        if (slots.Select(x => x.SlotIndex).Distinct().Count() != slots.Length ||
            slots.Select(x => x.RelicId).Distinct().Count() != slots.Length)
        {
            throw new ArgumentException("중복된 유물 또는 슬롯입니다.");
        }
    }

    public int? FirstEmpty => Enumerable.Range(0, _config.SlotCount)
        .Where(i => _slots.All(x => x.SlotIndex != i)).Cast<int?>().FirstOrDefault();

    public RelicStatSummary Summary(int combo)
    {
        return Calculate(_slots, combo, true);
    }

    public bool CanMove(int from, int to)
    {
        bool valid = to >= 0 && to < _config.SlotCount;
        return valid && HasSource(from, to);
    }

    private bool HasSource(int from, int to)
    {
        return from != to && _slots.Any(x => x.SlotIndex == from);
    }

    public RelicMovePreview Move(int from, int to, int combo)
    {
        ValidateSlot(to);
        if (!HasSource(from, to))
        {
            throw new ArgumentException("출발 슬롯을 확인하세요.");
        }

        var moved = _slots.Select(x => x.AtSlot(x.SlotIndex == from ? to : x.SlotIndex == to ? from : x.SlotIndex));
        return new RelicMovePreview
        {
            Before = Summary(combo),
            After = Calculate(moved.ToArray(), combo, false)
        };
    }

    public RelicMovePreview Replace(int slot, RelicDto incoming, int combo)
    {
        if (_slots.Any(x => x.RelicId == incoming.RelicId))
        {
            throw new ArgumentException("이미 장착된 유물입니다.");
        }

        var before = Summary(combo);
        var removed = before.Slots.Single(x => x.SlotIndex == slot);
        var effect = Primary(removed);
        var replacement = new UserRelicDto
        {
            SlotIndex = slot,
            RelicId = incoming.RelicId,
            PurchasePrice = incoming.Price
        };
        var next = _slots.Select(x => x.SlotIndex == slot ? replacement : x).ToArray();
        return new RelicMovePreview
        {
            Before = before,
            After = Calculate(next, combo, false, replacement),
            Removed = removed,
            Refund = RelicRefundCalculator.Calculate(removed, _config.RefundRate, BaseUses(effect)),
            LostGrowthBonus = RelicEffectResolver.Resolve(effect, removed.GrowthCount, combo, removed.Multiplier.Value)
                - RelicEffectResolver.Resolve(effect, 0, combo, removed.Multiplier.Value)
        };
    }

    private RelicStatSummary Calculate(UserRelicDto[] slots, int combo, bool current, UserRelicDto incoming = null)
    {
        var result = new RelicStatSummary(slots.OrderBy(x => x.SlotIndex).Select(x => x.AtSlot(x.SlotIndex)).ToArray());
        foreach (var item in result.Slots)
        {
            decimal scale = current && item.Multiplier.HasValue ? item.Multiplier.Value
                : AmplificationCalculator.Calculate(item, slots, _effects, _config.MaxAmplifyMultiplier);
            item.Multiplier = scale;
            var primary = Primary(item);
            if (!current || item.Interval == null)
            {
                item.Interval = RelicEffectResolver.Period(primary, scale);
            }

            bool updateUses = !current || item.MaxUses == null;
            if (BaseUses(primary) is int uses && updateUses)
            {
                item.MaxUses = RelicEffectResolver.Round(uses * scale);
            }

            if (primary.Initial.HasValue)
            {
                if (!current || item.MaxCharges == null)
                {
                    item.MaxCharges = RelicEffectResolver.Round(primary.Cap.Value * scale);
                }

                int charges = item.RelicId == incoming?.RelicId
                    ? RelicEffectResolver.Round(primary.Initial.Value * scale) : item.CurrentCharges;
                item.CurrentCharges = Math.Min(item.MaxCharges.Value, charges);
            }

            foreach (var effect in _effects.Where(e => e.RelicId == item.RelicId))
            {
                result.Add(effect.EffectType, RelicEffectResolver.Resolve(effect, item.GrowthCount, combo, scale));
                if (effect.Amount.HasValue)
                {
                    decimal amount = effect.Amount.Value * scale;
                    result.Add(effect.EffectType + "_amount", effect.EffectType == "sale_extra_chance"
                        ? amount : RelicEffectResolver.Round(amount));
                }
            }
        }

        return result;
    }

    private static int? BaseUses(RelicEffectDto effect)
    {
        return effect.RelicId == "R08" || effect.RelicId == "R11" ? (int?)effect.Amount : null;
    }

    private RelicEffectDto Primary(UserRelicDto item)
    {
        return _effects.Single(e => e.RelicId == item.RelicId && e.EffectIndex == 1);
    }

    private void ValidateSlot(int slot)
    {
        if (slot < 0 || slot >= _config.SlotCount)
        {
            throw new ArgumentOutOfRangeException(nameof(slot));
        }
    }
}
