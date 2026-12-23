using System;
using NUnit.Framework;

public class BuffEffectVisualTests
{
    [TestCase(1, 0.3f)]
    [TestCase(2, 0.5f)]
    [TestCase(3, 0.7f)]
    [TestCase(4, 1f)]
    public void OrdinaryAwardsAppearInOrderBeforeSharedFlight(int count, float duration)
    {
        var plan = new BuffEffectPlan(count, true, false, false, true);
        Assert.AreEqual(duration, plan.Duration);
        Assert.LessOrEqual(plan.Total + 0.08f, 1.5f);
        Assert.IsFalse(plan.CanSkip);
        for (int i = 1; i < count; i++)
        {
            Assert.Greater(plan.Appear(i), plan.Appear(i - 1));
        }
        Assert.Less(plan.Appear(count - 1), plan.Flight);
    }

    [Test]
    public void SpecialUsesItsOwnHistoryAndSimultaneousAwards()
    {
        var plan = new BuffEffectPlan(4, true, true, true, false);
        Assert.AreEqual(3f, 1f + plan.Total);
        Assert.AreEqual(0.75f, plan.Duration);
        Assert.AreEqual(plan.Appear(0), plan.Appear(3));
        Assert.IsFalse(plan.CanSkip);
        Assert.IsTrue(new BuffEffectPlan(4, true, true, false, true).CanSkip);
        Assert.IsTrue(new BuffEffectPlan(2, true, false, true, false).CanSkip);
    }

    [Test]
    public void SpecialWaitsForFocusAndResumeBeforeAdvancing()
    {
        var clock = new BuffEffectClock();
        clock.SetPaused(true);
        clock.SetFocus(false);
        clock.SetPaused(false);
        Assert.IsFalse(clock.CanAdvance());
        Assert.IsFalse(clock.AcceptsInput);
        clock.SetFocus(true);
        Assert.IsFalse(clock.CanAdvance());
        Assert.IsTrue(clock.CanAdvance());
        for (int count = 0; count <= 4; count++)
        {
            var plan = new BuffEffectPlan(count, true, true, false, true);
            Assert.AreEqual(3f, 1f + plan.Total);
            Assert.AreEqual(count > 0, plan.CanSkip);
        }
    }

    [Test]
    public void NoAcquisitionDoesNotCreateAwardWaitOrSkip()
    {
        Assert.AreEqual(0, new BuffEffectPlan(0, false, false, true, true).Total);
        var destruction = new BuffEffectPlan(0, true, true, true, true);
        Assert.IsFalse(destruction.CanSkip);
        Assert.AreEqual(0, destruction.Duration);
    }

    [Test]
    public void CounterFollowsInstanceWhenSlotsMove()
    {
        var id = Guid.NewGuid();
        var previous = new[]
        {
            new BuffStateDto { SourceId = "B03", InstanceId = Guid.NewGuid(), RemainingUses = 1 },
            new BuffStateDto { SourceId = "B03", InstanceId = id, RemainingUses = 3 }
        };
        var current = new BuffStateDto { SourceId = "B03", InstanceId = id, RemainingUses = 2 };
        Assert.IsTrue(BuffEffectPlan.UsesDecreased(previous, current));
        current.InstanceId = Guid.NewGuid();
        Assert.IsFalse(BuffEffectPlan.UsesDecreased(previous, current));
        Assert.IsFalse(BuffEffectPlan.UsesDecreased(null, current));
    }

    [Test]
    public void EndWaitsOnlyForMatchingConsumption()
    {
        var end = new BuffEventDto { Type = "end", BuffId = "B04" };
        var consume = new BuffEventDto { Type = "consume", BuffId = "B03" };
        var events = new[] { consume, end };
        Assert.AreEqual(0, BuffEffectPlan.EndDelay(end, events));
        consume.BuffId = "B04";
        Assert.AreEqual(0.24f, BuffEffectPlan.EndDelay(end, events));
        consume.InstanceId = Guid.NewGuid();
        Assert.AreEqual(0, BuffEffectPlan.EndDelay(end, events));
    }

    [Test]
    public void TargetsExactInstanceAcrossReordering()
    {
        var id = Guid.NewGuid();
        var item = new BuffEventDto { BuffId = "B03", InstanceId = id, Type = "end" };
        var other = new BuffStateDto { SourceId = "B03", InstanceId = Guid.NewGuid() };
        var match = new BuffStateDto { SourceId = "B03", InstanceId = id };
        Assert.AreEqual(1, BuffEffectPlan.FindSlot(new[] { other, match }, item));
        Assert.AreEqual(-1, BuffEffectPlan.FindSlot(new[] { other }, item));
        Assert.AreEqual(-1, BuffEffectPlan.FindSlot(null, item));
    }
}
