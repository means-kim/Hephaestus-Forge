using System.Text.Json;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public class RelicVisualTests
{
    [Test]
    public void CatalogMatchesAllTwentyImportedSprites()
    {
        var catalog = AssetDatabase.LoadAssetAtPath<RelicAssetCatalog>("Assets/07_Data/Relic/RelicAssetCatalog.asset");
        Assert.That(catalog, Is.Not.Null);
        Assert.That(new SerializedObject(catalog).FindProperty("_entries").arraySize, Is.EqualTo(20));
        for (int n = 1; n <= 20; n++)
        {
            string id = $"R{n:00}";
            Sprite icon = catalog.GetIcon(id);
            Assert.That(icon, Is.Not.Null, id);
            Assert.That(AssetDatabase.GetAssetPath(icon), Does.StartWith($"Assets/03_Sprite/Relic/{id}_"));
            Assert.That(icon.texture.filterMode, Is.EqualTo(FilterMode.Point));
        }

        Assert.That(catalog.GetIcon(null), Is.Null);
        Assert.That(catalog.GetIcon("R21"), Is.Null);
    }

    [Test]
    public void FallbackDistinguishesEmptyAndMissingIcon()
    {
        var item = Slot("R11", 3);
        Assert.That(RelicText.IconFallback(null, false), Is.EqualTo("—"));
        Assert.That(RelicText.IconFallback(item, false), Is.EqualTo("R11"));
        Assert.That(RelicText.IconFallback(item, true), Is.Empty);
    }

    [Test]
    public void PreviewUsesItsOwnEdgesWithoutChangingCurrentConnections()
    {
        var current = new RelicStatSummary(new[] { Slot("R03", 2, 1.75m), Slot("R15", 1), Slot("R02", 0, 1.75m) });
        var preview = new RelicStatSummary(new[] { Slot("R15", 3), Slot("R03", 2, 1.75m), Slot("R02", 0) });

        Assert.That(RelicConnections.HasLine(preview, 0), Is.False);
        Assert.That(RelicConnections.HasLine(preview, 1), Is.False);
        Assert.That(RelicConnections.HasLine(preview, 2), Is.True);
        Assert.That(RelicConnections.HasLine(current, 0), Is.True);
        Assert.That(RelicConnections.HasLine(current, 1), Is.True);
        Assert.That(RelicConnections.HasLine(current, 2), Is.False);
        Assert.That(RelicConnections.HasLine(null, 2), Is.False);
    }

    [Test]
    public void ConnectionsRequireAdjacentAmplifiedTargetAndResonance()
    {
        var state = new RelicStatSummary(new[] { Slot("R15", 0), Slot("R01", 1), Slot("R03", 2, 2m), Slot("R15", 4) });
        for (int i = -1; i <= 4; i++)
        {
            Assert.That(RelicConnections.HasLine(state, i), Is.False);
        }
    }

    [Test]
    public void LastProtectionKeepsOriginalIconForDepletionAndOtherSlotsReactSeparately()
    {
        var changes = new RelicActionDto
        {
            Events = new[] { Event(2, "R11", "consume"), Event(0, "R12", "charge"), Event(2, "R11", "protect") },
            Removed = new[] { new RelicEventDto { SlotIndex = 2, RelicId = "R11", Reason = "depleted" } }
        };
        var protection = new EnhanceProtectionDto { RelicId = "R11", Type = "full" };
        var cue = RelicEffectCue.ForSlot(changes, protection, 2);
        Assert.That(cue.RelicId, Is.EqualTo("R11"));
        Assert.That(cue.IsProtection && cue.Depleted, Is.True);
        Assert.That(cue.Consumed, Is.True);
        Assert.That(RelicEffectCue.ForSlot(changes, protection, 0).Message, Is.EqualTo("충전"));
        Assert.That(RelicEffectCue.ForSlot(changes, protection, 1), Is.Null);
    }

    [TestCase("R18", "full", true)]
    [TestCase("R16", "drop_nullify", false)]
    [TestCase("R19", "replace_drop", false)]
    public void ProtectionDoesNotImplyConsumption(string id, string type, bool shield)
    {
        var changes = new RelicActionDto { Events = new[] { Event(1, id, "protect") } };
        var protection = new EnhanceProtectionDto { RelicId = id, Type = type };
        var cue = RelicEffectCue.ForSlot(changes, protection, 1);
        Assert.That(cue.IsProtection, Is.EqualTo(shield));
        Assert.That(cue.Consumed, Is.False);
        Assert.That(cue.Depleted, Is.False);
    }

    [TestCase(2, 3, false)]
    [TestCase(3, 3, true)]
    [TestCase(3, 5, false)]
    [TestCase(5, 5, true)]
    public void ChargeWithoutCapacityUsesOnlyTheMatchingSlot(int current, int limit, bool full)
    {
        const string payload = @"{""changed"":[{""slot_index"":2,""relic_id"":""R18"",""instance_id"":""a"",
            ""current_charges"":#,""trigger_progress"":0}],""removed"":[],
            ""events"":[{""type"":""charge"",""slot_index"":2,""relic_id"":""R18""}]}";
        var changes = JsonSerializer.Deserialize<RelicActionDto>(payload.Replace("#", current.ToString()));
        var slot = new UserRelicDto { SlotIndex = 2, RelicId = "R18", InstanceId = "a", MaxCharges = limit, CurrentCharges = current - 1 };
        var cue = RelicEffectCue.ForSlot(changes, null, 2, slot);
        Assert.AreEqual(full, cue.Full);
        Assert.AreEqual(full ? "충전 완료" : "충전", cue.Message);
        Assert.IsNull(changes.Changed[0].MaxCharges);
        slot.MaxCharges = current;
        Assert.IsFalse(RelicEffectCue.ForSlot(changes, null, 2, slot.AtSlot(1)).Full);
        slot.RelicId = "R19";
        Assert.IsFalse(RelicEffectCue.ForSlot(changes, null, 2, slot).Full);
        slot.RelicId = "R18";
        slot.InstanceId = "b";
        Assert.IsFalse(RelicEffectCue.ForSlot(changes, null, 2, slot).Full);
    }

    [Test]
    public void ChargedSlotUsesItsOwnLimitAndProtectionTakesPriority()
    {
        var charge = Slot("R18", 2);
        charge.MaxCharges = charge.CurrentCharges = 3;
        var changes = new RelicActionDto
        {
            Changed = new[] { charge },
            Events = new[] { Event(2, "R18", "charge"), Event(3, "R19", "protect"), Event(4, "R01", "trigger") }
        };
        var protection = new EnhanceProtectionDto { RelicId = "R19", Type = "replace_drop" };
        var charged = RelicEffectCue.ForSlot(changes, protection, 2);
        var shield = RelicEffectCue.ForSlot(changes, protection, 3);
        Assert.IsTrue(charged.Full);
        Assert.IsTrue(shield.Absorbs);
        Assert.Less(shield.Priority, charged.Priority);
        Assert.Less(charged.Priority, RelicEffectCue.ForSlot(changes, protection, 4).Priority);
        charge.CurrentCharges = 2;
        Assert.IsFalse(RelicEffectCue.ForSlot(changes, protection, 2).Full);
    }

    [Test]
    public void OnlyConfirmedSlotMayShowShieldConsumptionOrDepletion()
    {
        var changes = new RelicActionDto
        {
            Events = new[]
            {
                Event(0, "R11", "protect"), Event(0, "R11", "consume"),
                Event(1, "R18", "protect"), Event(1, "R18", "consume"),
                Event(2, "R19", "consume"), Event(2, "R19", "charge"), Event(3, "R14", "growth")
            },
            Removed = new[] { new RelicEventDto { SlotIndex = 0, RelicId = "R11", Reason = "depleted" } }
        };
        var protection = new EnhanceProtectionDto { RelicId = "R18", SlotIndex = 1, Type = "full" };
        Assert.IsNull(RelicEffectCue.ForSlot(changes, protection, 0));
        var actual = RelicEffectCue.ForSlot(changes, protection, 1);
        Assert.IsTrue(actual.ShowsShield);
        Assert.IsTrue(actual.Consumed);
        Assert.IsTrue(RelicEffectCue.ForSlot(changes, protection, 2).IsChargingOnly);
        Assert.IsNull(RelicEffectCue.ForSlot(changes, null, 1));
        Assert.AreEqual("성장", RelicEffectCue.ForSlot(changes, null, 3).Message);
    }

    [Test]
    public void ContractOnlyBreaksForTheConfirmedSlotEvenWhenRecharged()
    {
        var changes = new RelicActionDto
        {
            Events = new[] { Event(1, "R19", "charge"), Event(1, "R19", "protect"), Event(1, "R19", "consume") }
        };
        var protection = new EnhanceProtectionDto { SlotIndex = 2, RelicId = "R19", Type = "replace_drop" };
        var charge = RelicEffectCue.ForSlot(changes, protection, 1);
        Assert.IsTrue(charge.IsChargingOnly);
        Assert.IsFalse(charge.BreaksChain);
        protection.SlotIndex = 1;
        var active = RelicEffectCue.ForSlot(changes, protection, 1);
        Assert.IsTrue(active.BreaksChain);
        Assert.IsFalse(active.IsChargingOnly);
        Assert.IsFalse(active.IsProtection);
        Assert.IsFalse(active.ShowsShield);
        Assert.AreEqual("하락 -10", active.ActionText(-10, true));
    }

    [Test]
    public void TimeRelicReturnsToTheSameSlot()
    {
        Assert.AreEqual(0, RelicEffectView.ReturnTravel(0));
        Assert.AreEqual(1, RelicEffectView.ReturnTravel(0.5f), 0.0001f);
        Assert.AreEqual(RelicEffectView.ReturnTravel(0.25f), RelicEffectView.ReturnTravel(0.75f), 0.0001f);
        Assert.AreEqual(0, RelicEffectView.ReturnTravel(1), 0.0001f);
    }

    [Test]
    public void PassiveStateAndReplacementDoNotTriggerDepletion()
    {
        var changes = new RelicActionDto
        {
            Changed = new[] { Slot("R03", 0) },
            Removed = new[] { new RelicEventDto { SlotIndex = 0, RelicId = "R01", Reason = "replaced" } }
        };
        Assert.That(RelicEffectCue.ForSlot(changes, null, 0), Is.Null);
    }

    private static UserRelicDto Slot(string id, int index, decimal multiplier = 1m)
    {
        return new UserRelicDto { RelicId = id, SlotIndex = index, Multiplier = multiplier };
    }

    private static RelicEventDto Event(int index, string id, string type)
    {
        return new RelicEventDto { SlotIndex = index, RelicId = id, Type = type };
    }
}
