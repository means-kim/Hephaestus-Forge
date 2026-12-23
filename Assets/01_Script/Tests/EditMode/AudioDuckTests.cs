using System;
using System.Reflection;
using NUnit.Framework;

public class AudioDuckTests
{
    private static AudioDuckMix Create() => new(new[]
    {
        new AudioDuckLevel(AudioDuckCause.Paused, 0.6f, 0),
        new AudioDuckLevel(AudioDuckCause.Shop, 0.5f, 0),
        new AudioDuckLevel(AudioDuckCause.Synergy, 0.5f, 0.4f)
    }, 0.3f);

    [Test]
    public void PauseReachesTargetAndReturnsInThreeTenths()
    {
        var mix = Create();
        mix.Hold(AudioDuckCause.Paused, true);
        mix.Advance(0.15f);
        Assert.AreEqual(0.7f, mix.Music, 0.001f);
        // 내려가는 도중에 풀어도 튀지 않고 그 값에서 돌아온다.
        mix.Hold(AudioDuckCause.Paused, false);
        mix.Advance(0.15f);
        Assert.AreEqual(0.85f, mix.Music, 0.001f);
        mix.Advance(0.15f);
        Assert.AreEqual(1, mix.Music, 0.001f);
        Assert.AreEqual(1, mix.Ambience);
    }

    [Test]
    public void PulseReturnsToRemainingHold()
    {
        var mix = Create();
        mix.Hold(AudioDuckCause.Shop, true);
        mix.Snap();
        mix.Pulse(AudioDuckCause.Synergy);
        mix.Advance(0.3f);
        Assert.AreEqual(0.5f, mix.Music, 0.001f);
        Assert.AreEqual(0.6f, mix.Ambience, 0.001f);
        mix.Advance(0.3f);
        Assert.AreEqual(0.5f, mix.Music, 0.001f);
        Assert.AreEqual(1, mix.Ambience, 0.001f);
    }

    // 상점과 일시정지, 연출이 겹친 채 나갔다가 하나만 닫고 돌아온다.
    [TestCase(AudioDuckCause.Paused, 0.5f)]
    [TestCase(AudioDuckCause.Shop, 0.4f)]
    public void LongReturnFrameFollowsRemainingHold(AudioDuckCause closed, float music)
    {
        var mix = Create();
        mix.Hold(AudioDuckCause.Shop, true);
        mix.Hold(AudioDuckCause.Paused, true);
        mix.Pulse(AudioDuckCause.Synergy);
        mix.Advance(0.1f);
        mix.Advance(10);
        Assert.AreEqual(0.4f, mix.Music, 0.001f);
        Assert.AreEqual(1, mix.Ambience, 0.001f);
        mix.Hold(closed, false);
        mix.Advance(0.3f);
        Assert.AreEqual(music, mix.Music, 0.001f);
        Assert.AreEqual(1, mix.Ambience, 0.001f);
    }

    [Test]
    public void SnapDropsUnfinishedPulse()
    {
        var mix = Create();
        mix.Hold(AudioDuckCause.Shop, true);
        mix.Pulse(AudioDuckCause.Synergy);
        mix.Snap();
        Assert.AreEqual(0.5f, mix.Music, 0.001f);
        Assert.AreEqual(1, mix.Ambience, 0.001f);
    }

    [TestCase("great_success", null, false, false, AudioDuckCause.GreatSuccess)]
    [TestCase("great_failure", null, false, false, AudioDuckCause.GreatFailure)]
    [TestCase("destroy", null, true, false, AudioDuckCause.Destruction)]
    [TestCase("destroy", "full", false, false, AudioDuckCause.Protection)]
    [TestCase("success", null, false, false, null)]
    [TestCase("great_success", null, false, true, null)]
    public void EnhanceResultRequestsOneDuck(
        string type, string protection, bool destroyed, bool final, AudioDuckCause? expected)
    {
        var effects = new PlayEnhanceEffectUseCase(null, null, null, null, null, null);
        var ducks = new WatchAudioDuckUseCase(effects);
        AudioDuckCause? requested = null;
        int count = 0;
        ducks.Requested += cause =>
        {
            requested = cause;
            count++;
        };
        var result = new EnhanceResultDto
        {
            InitialResult = type,
            LevelBefore = 20,
            LevelAfter = 20,
            IsDestroyed = destroyed,
            IsFinal = final,
            Protection = protection == null ? null : new EnhanceProtectionDto { Type = protection },
            Evolution = new EnhanceEvolutionDto { FirstReachedIndices = Array.Empty<int>() },
            Special = new EnhanceSpecialDto { Boundaries = Array.Empty<int>() }
        };
        var diff = new EquipmentEvolutionDiff(EquipmentTestData.CreateResolver(), 20, 20);
        var handler = (Delegate)typeof(PlayEnhanceEffectUseCase)
            .GetField(nameof(PlayEnhanceEffectUseCase.ResultRequested), BindingFlags.Instance | BindingFlags.NonPublic)
            .GetValue(effects);
        handler.DynamicInvoke(new EnhancePresentationPlan(result, diff, 0));
        Assert.AreEqual(expected, requested);
        Assert.AreEqual(expected == null ? 0 : 1, count);
    }
}
