using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

// 단계별 외형, 등급, 발광과 연출 선택을 확인한다.
public class EquipmentDomainTests
{
    private EquipmentAppearanceResolver _resolver;
    private EquipmentGlowCalculator _glow;

    [SetUp]
    public void SetUp()
    {
        _resolver = EquipmentTestData.CreateResolver();
        _glow = new EquipmentGlowCalculator(EquipmentTestData.CreateConfig());
    }

    [TestCase(0, 0, EquipmentGrade.Common)]
    [TestCase(4, 0, EquipmentGrade.Common)]
    [TestCase(5, 1, EquipmentGrade.Uncommon)]
    [TestCase(14, 2, EquipmentGrade.Uncommon)]
    [TestCase(15, 3, EquipmentGrade.Rare)]
    [TestCase(30, 6, EquipmentGrade.Epic)]
    [TestCase(74, 14, EquipmentGrade.Legendary)]
    [TestCase(75, 15, EquipmentGrade.Mythic)]
    [TestCase(99, 19, EquipmentGrade.Mythic)]
    [TestCase(100, 20, EquipmentGrade.Transcendent)]
    public void Resolver_단계에_맞는_외형과_등급을_찾는다(int level, int index, EquipmentGrade grade)
    {
        Assert.That(_resolver.GetDefinition(level).AppearanceIndex, Is.EqualTo(index));
        Assert.That(_resolver.GetGrade(level), Is.EqualTo(grade));
    }

    [TestCase(15, 1f, 1f)]
    [TestCase(17, 1.2f, 1.1f)]
    [TestCase(19, 1.4f, 1.2f)]
    [TestCase(20, 1f, 1f)]
    [TestCase(14, 1f, 1f)]
    [TestCase(100, 1f, 1f)]
    public void Glow_희귀_이상에서만_구간_안에서_강해진다(int level, float emission, float auraScale)
    {
        (float Emission, float AuraScale) result = _glow.Calculate(level, _resolver.GetGrade(level), 1);

        Assert.That(result.Emission, Is.EqualTo(emission).Within(0.0001f));
        Assert.That(result.AuraScale, Is.EqualTo(auraScale).Within(0.0001f));
    }

    [TestCase(4, 5, "1", "", EquipmentEffect.Evolution)]
    [TestCase(9, 10, "2", "10", EquipmentEffect.None)]
    [TestCase(9, 10, "2", "", EquipmentEffect.Evolution)]
    [TestCase(35, 34, "", "", EquipmentEffect.None)]
    [TestCase(34, 35, "", "", EquipmentEffect.None)]
    [TestCase(9, 9, "", "10", EquipmentEffect.None)]
    [TestCase(99, 100, "20", "100", EquipmentEffect.FinalEvolution)]
    public void Diff_최초_도달에만_진화_연출을_고른다(int from, int to, string reached, string special, EquipmentEffect effect)
    {
        var diff = new EquipmentEvolutionDiff(_resolver, from, to);

        Assert.That(diff.GetEffect(Parse(reached), Parse(special)), Is.EqualTo(effect));
    }

    [TestCase(34, 35, true, false)]
    [TestCase(14, 15, true, true)]
    [TestCase(15, 14, true, true)]
    [TestCase(16, 18, false, false)]
    public void Diff_외형과_등급_변경을_구분한다(int from, int to, bool isAppearanceChanged, bool isGradeChanged)
    {
        var diff = new EquipmentEvolutionDiff(_resolver, from, to);

        Assert.That(diff.IsAppearanceChanged, Is.EqualTo(isAppearanceChanged));
        Assert.That(diff.IsGradeChanged, Is.EqualTo(isGradeChanged));
    }

    [TestCase(99, null, true, true)]
    [TestCase(100, null, false, false)]
    [TestCase(50, 2, false, true)]
    public void ActionPolicy_상태별_행동을_정한다(int level, int? slot, bool canEnhance, bool canSell)
    {
        var equipment = new EquipmentInstance(new EquipmentInstanceDto { CurrentLevel = level, SlotIndex = slot });

        Assert.That(EquipmentActionPolicy.CanEnhance(equipment), Is.EqualTo(canEnhance));
        Assert.That(EquipmentActionPolicy.CanSellOrStore(equipment), Is.EqualTo(canSell));
    }

    [TestCase(30)]
    [TestCase(60)]
    [TestCase(90)]
    [TestCase(120)]
    [TestCase(144)]
    [TestCase(240)]
    public void 지급과_진화는_지정한_시간에_도달한_첫_프레임에_끝난다(int fps)
    {
        foreach (int milliseconds in new[] { 200, 250, 300, 500, 1500, 7000 })
        {
            var clock = new EquipmentEffectClock();
            float seconds = milliseconds / 1000f;
            int frames = (milliseconds * fps + 999) / 1000;
            for (int i = 0; i < frames - 1; i++)
            {
                clock.Advance(1f / fps);
            }
            Assert.Less(clock.Elapsed, seconds);
            clock.Advance(1f / fps);
            Assert.GreaterOrEqual(clock.Elapsed, seconds);
        }
    }

    [TestCase(0f, FinalEvolutionPhase.Gather, 0f)]
    [TestCase(2.25f, FinalEvolutionPhase.Strike, 0.5f)]
    [TestCase(3.5f, FinalEvolutionPhase.Silence, 0f)]
    [TestCase(6.5f, FinalEvolutionPhase.Shine, 0.5f)]
    [TestCase(7f, FinalEvolutionPhase.Finished, 1f)]
    public void Timeline_시간을_구간으로_바꾼다(float elapsed, FinalEvolutionPhase phase, float progress)
    {
        Assert.That(FinalEvolutionTimeline.Get(elapsed), Is.EqualTo((phase, progress)));
    }

    private static List<int> Parse(string values)
    {
        return values.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(int.Parse).ToList();
    }
}
