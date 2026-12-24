using System;
using NUnit.Framework;
using UnityEngine;

public class BuffEffectVisualTests
{
    [Test]
    public void 한_파괴에서_동일한_지급만_한번_표시한다()
    {
        var awards = new System.Collections.Generic.List<BuffEventDto>();
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        Guid?[] ids = { first, second, first, null, null };
        foreach (var id in ids)
        {
            BuffEffectPlan.AddAward(awards, new BuffEventDto { Type = "acquire", BuffId = "B01", InstanceId = id });
        }
        CollectionAssert.AreEqual(new Guid?[] { first, second, null, null }, awards.ConvertAll(item => item.InstanceId));
    }

    [TestCase(1, 0.3f)]
    [TestCase(2, 0.5f)]
    [TestCase(3, 0.7f)]
    [TestCase(4, 1f)]
    public void OrdinaryAwardsAppearInOrderBeforeSharedFlight(int count, float duration)
    {
        var plan = new BuffEffectPlan(count, true, false, false, true);
        Assert.IsTrue(plan.PlayIndividualAwardSound);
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
        Assert.AreEqual(0.75f, plan.Duration);
        Assert.AreEqual(plan.Appear(0), plan.Appear(3));
        Assert.IsFalse(plan.CanSkip);
        Assert.IsTrue(new BuffEffectPlan(4, true, true, false, true).CanSkip);
        Assert.IsTrue(new BuffEffectPlan(2, true, false, true, false).CanSkip);
    }

    [TestCase(1, false)]
    [TestCase(4, false)]
    [TestCase(4, true)]
    public void 긴_프레임_하나로_획득의_시작과_종료를_함께_지나지_않는다(int count, bool special)
    {
        var plan = new BuffEffectPlan(count, true, special, false, false, hasInheritance: true);
        float time = plan.Start - 0.01f;
        time += BuffEffectClock.Limit(3f);
        Assert.GreaterOrEqual(time, plan.Appear(0));
        Assert.Less(time, plan.Total);
        Assert.AreEqual(0.02f, BuffEffectClock.Limit(0.02f));
    }

    [TestCase(true)]
    [TestCase(false)]
    public void 창을_떠난_축복만_결과_대기_창_위에_그린다(bool leftBeforePlaying)
    {
        var parent = new GameObject("화면", typeof(Canvas));
        var root = new GameObject("축복", typeof(RectTransform));
        root.transform.SetParent(parent.transform, false);
        try
        {
            var layer = new BuffPlaybackLayer(root);
            layer.SetPlaying(true);
            Assert.IsNull(root.GetComponent<Canvas>());
            layer.SetPlaying(!leftBeforePlaying);
            layer.Leave();
            layer.SetPlaying(true);
            var canvas = root.GetComponent<Canvas>();
            Assert.IsTrue(canvas.overrideSorting);
            Assert.AreEqual(BuffPlaybackLayer.Order, canvas.sortingOrder);

            layer.SetPlaying(false);
            Assert.IsFalse(canvas.overrideSorting);
            layer.Settle();
            layer.SetPlaying(true);
            Assert.IsFalse(canvas.overrideSorting);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(parent);
        }
    }

    [Test]
    public void 재생하는_동안만_먼저_열린_창보다_앞에_그린다()
    {
        var parent = new GameObject("화면", typeof(Canvas));
        var root = new GameObject("축복", typeof(RectTransform));
        var popup = new GameObject("확률 상세", typeof(RectTransform));
        root.transform.SetParent(parent.transform, false);
        popup.transform.SetParent(parent.transform, false);
        try
        {
            var layer = new BuffPlaybackLayer(root);
            layer.SetPlaying(true);
            layer.RestoreOrder();
            layer.SetPlaying(true);
            Assert.Greater(root.transform.GetSiblingIndex(), popup.transform.GetSiblingIndex());
            Assert.IsNull(root.GetComponent<Canvas>());

            layer.SetPlaying(false);
            layer.RestoreOrder();
            Assert.Less(root.transform.GetSiblingIndex(), popup.transform.GetSiblingIndex());
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(parent);
        }
    }

    [TestCase(false)]
    [TestCase(true)]
    public void 창으로_돌아온_첫_클릭은_축복을_건너뛰지_않는다(bool accepts)
    {
        var root = new GameObject("스킵");
        try
        {
            var guard = root.AddComponent<BuffSkipPressGuard>();
            guard.Initialize(() => accepts);
            var click = new UnityEngine.EventSystems.PointerEventData(null) { eligibleForClick = true };
            guard.OnPointerDown(click);
            Assert.AreEqual(accepts, click.eligibleForClick);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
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
            Assert.IsFalse(plan.PlayIndividualAwardSound);
            Assert.AreEqual(count > 0, plan.CanSkip);
        }
    }

    [TestCase(false, false)]
    [TestCase(false, true)]
    [TestCase(true, false)]
    [TestCase(true, true)]
    public void DestructionRevealsOneBladeAcrossAllAwardCounts(bool special, bool inheritance)
    {
        for (int count = 0; count <= 4; count++)
        {
            var plan = new BuffEffectPlan(count, true, special, true, true, inheritance);
            if (special)
            {
                Assert.AreEqual(FinalImpactSequence.DestructionSeconds, FinalImpactSequence.StrikeSeconds + plan.Total);
            }
            else
            {
                Assert.LessOrEqual(0.08f + plan.VisualEnd, 1.5f);
            }
            int openings = 0;
            float previous = 0;
            for (int frame = 0; frame <= 120; frame++)
            {
                float progress = plan.ReplacementProgress(frame / 60f);
                Assert.GreaterOrEqual(progress, previous);
                if (previous == 0 && progress > 0)
                {
                    openings++;
                }
                previous = progress;
            }
            Assert.AreEqual(1, openings);
            Assert.AreEqual(1f, previous, 0.0001f);
            if (!inheritance)
            {
                Assert.AreEqual(0f, plan.RebirthAlpha(0, 0.2f));
            }
        }
        var protectedPlan = new BuffEffectPlan(0, false, false, false, false, hasInheritance: true);
        Assert.AreEqual(0f, protectedPlan.ReplacementProgress(3));
        Assert.AreEqual(0f, protectedPlan.RebirthAlpha(0, 0.2f));
    }

    [Test]
    public void InheritanceStagesShareTheExistingBladeReveal()
    {
        foreach (bool special in new[] { false, true })
        {
            var plan = new BuffEffectPlan(4, true, special, true, true, hasInheritance: true);
            int next = 0;
            for (int frame = 0; frame <= 120; frame++)
            {
                float t = plan.Total * frame / 120;
                if (plan.RebirthAlpha(next, t) > 0)
                {
                    Assert.GreaterOrEqual(plan.RebirthElapsed(next, t), 0f);
                    next++;
                }
                if (plan.ReplacementProgress(t) > 0)
                {
                    Assert.AreEqual(4, next);
                    Assert.AreEqual(0f, plan.RebirthAlpha(3, t));
                }
            }
            Assert.AreEqual(4, next);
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
    public void 시간이_다_된_버프만_종료_이벤트가_된다()
    {
        var timed = new BuffStateDto { SourceId = "B02", InstanceId = Guid.NewGuid(), Level = 3, DurationMs = 5000 };
        var counted = new BuffStateDto { SourceId = "B03", InstanceId = Guid.NewGuid(), RemainingUses = 1 };
        var before = new[] { timed, counted };
        BuffEventDto ending = BuffEffectPlan.TimerEnd(before, new[] { counted });
        Assert.AreEqual(("end", "B02", timed.InstanceId, 3), (ending.Type, ending.BuffId, ending.InstanceId, ending.Level));
        Assert.IsNull(BuffEffectPlan.TimerEnd(before, new[] { timed }));
        Assert.IsNull(BuffEffectPlan.TimerEnd(new[] { counted }, new BuffStateDto[0]));
    }

    [Test]
    public void 획득한_칸은_도착할_때까지_숨긴다()
    {
        var slot = new GameObject("Slot", typeof(RectTransform));
        try
        {
            var icon = slot.AddComponent<BuffIconView>();
            icon.SetArriving(false);
            Assert.IsNull(slot.GetComponent<CanvasGroup>());
            icon.SetArriving(true);
            var group = slot.GetComponent<CanvasGroup>();
            Assert.AreEqual((0f, false), (group.alpha, group.blocksRaycasts));
            icon.SetArriving(false);
            Assert.AreEqual((1f, true), (group.alpha, group.blocksRaycasts));
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(slot);
        }
    }

    [Test]
    public void 동시_축복은_슬롯_순서로_늘어놓고_없는_칸은_뒤에_둔다()
    {
        BuffStateDto Slot(string id) => new() { SourceId = id, InstanceId = Guid.NewGuid() };
        var slots = new[] { Slot("B05"), Slot("B02"), Slot("B03"), Slot("B07") };
        BuffEventDto Award(BuffStateDto slot) => new() { BuffId = slot.SourceId, InstanceId = slot.InstanceId };
        var missing = new BuffEventDto { BuffId = "B08", InstanceId = Guid.NewGuid() };
        var awards = new System.Collections.Generic.List<BuffEventDto>
        {
            missing, Award(slots[3]), Award(slots[0]), Award(slots[2]), Award(slots[1])
        };
        BuffEffectPlan.OrderBySlot(awards, slots);
        CollectionAssert.AreEqual(new[] { "B05", "B02", "B03", "B07", "B08" }, awards.ConvertAll(item => item.BuffId));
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
