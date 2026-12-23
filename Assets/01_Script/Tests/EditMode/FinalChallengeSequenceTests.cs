using Cysharp.Threading.Tasks;
using NUnit.Framework;

public class FinalChallengeSequenceTests
{
    [TestCase(true, true)]
    [TestCase(true, false)]
    [TestCase(false, true)]
    public void FirstGaugeRequiresResumedEquipmentAndObservedReset(bool resume, bool cleared)
    {
        var sequence = Ready();
        sequence.ObserveGauge(0.99f);
        sequence.Leave();
        Assert.IsTrue(sequence.Enter(true, resume, cleared));
        sequence.AdvanceEntry(1);
        sequence.ObserveGauge(0.7f);
        Assert.AreEqual(resume && cleared, sequence.Heartbeat);
        sequence.ObserveGauge(0.99f);
        Assert.AreEqual(resume && cleared, sequence.Silent);
        sequence.ObserveGauge(0);
        AssertRestored(sequence);
    }

    [TestCase("success", false, 1f)]
    [TestCase("destroy", true, 2.5f)]
    [TestCase("destroy", false, 3f)]
    public void OnlyTheNeutralStrikePrecedesTheHandoff(string type, bool defended, float total)
    {
        var result = new EnhanceResultDto
        {
            IsFinal = true,
            InitialResult = type,
            IsCleared = type == "success",
            IsDestroyed = type == "destroy" && !defended,
            Protection = defended ? new EnhanceProtectionDto { Type = "full" } : null,
            Evolution = new EnhanceEvolutionDto { FirstReachedIndices = System.Array.Empty<int>() },
            Special = new EnhanceSpecialDto { Boundaries = System.Array.Empty<int>() }
        };
        var diff = new EquipmentEvolutionDiff(EquipmentTestData.CreateResolver(), 99, result.IsCleared ? 100 : 99);
        var sequence = new FinalImpactSequence(new EnhancePresentationPlan(result, diff, 0));
        for (int i = 0; i < 9; i++)
        {
            sequence.Advance(0.1f, true);
        }
        sequence.Suspend();
        sequence.Advance(30, true);
        Assert.IsTrue(sequence.Striking);
        Assert.IsFalse(sequence.Defending);
        sequence.Advance(0.1f, true);
        Assert.IsFalse(sequence.Striking);
        Assert.AreEqual(defended, sequence.Defending);
        Assert.AreEqual(result.IsCleared, sequence.Finished);
        Assert.AreEqual(total, sequence.Duration);
        for (int frame = 10; frame < (int)(total * 10); frame++)
        {
            Assert.IsFalse(sequence.Finished);
            sequence.Advance(0.1f, true);
        }
        Assert.IsTrue(sequence.Finished);
        Assert.AreEqual(total, sequence.Age);
    }

    [Test]
    public void DefenseReturnsToReadyWithoutEntryOrStaleCharge()
    {
        var sequence = Ready();
        sequence.ObserveGauge(1);
        sequence.Leave();
        Assert.IsTrue(sequence.Enter(true, resume: true));
        Assert.IsFalse(sequence.Entering);
        Assert.IsFalse(sequence.AdvanceEntry(0.1f));
        sequence.ObserveGauge(1);
        AssertRestored(sequence);
        sequence.ObserveGauge(0);
        sequence.ObserveGauge(0.2f);
        Assert.AreEqual(0.3f, sequence.ChargeSeconds, 0.001f);
    }

    [TestCase(0.35f, 0)]
    [TestCase(0.6f, 0)]
    [TestCase(0.7f, 0.5f)]
    [TestCase(0.8f, 1)]
    [TestCase(0.9f, 1)]
    public void FinalHammerStopsBeforeNeutralShock(float age, float descent)
    {
        Assert.AreEqual(descent, FinalImpactView.Descent(age), 0.0001f);
    }

    [TestCase(false, 60)]
    [TestCase(true, 20)]
    public void EntryFinishesOnBoundaryFrame(bool seen, int frames)
    {
        var sequence = new FinalChallengeSequence();
        sequence.Enter(seen);
        for (int i = 1; i < frames; i++)
        {
            Assert.IsFalse(sequence.AdvanceEntry(0.05f));
        }
        Assert.IsTrue(sequence.AdvanceEntry(0.05f));
        Assert.AreEqual(sequence.Duration, sequence.Age);
        Assert.IsFalse(sequence.AdvanceEntry(0.05f));
    }

    [TestCase(false, 3)]
    [TestCase(true, 1)]
    public void EntryUsesProvidedHistoryAndFinishesOnce(bool seen, int seconds)
    {
        var sequence = new FinalChallengeSequence();
        Assert.IsTrue(sequence.Enter(seen));
        Assert.IsFalse(sequence.AdvanceEntry(seconds - 0.01f));
        Assert.IsFalse(sequence.Enter(!seen));
        Assert.AreEqual(seconds, sequence.Duration);
        Assert.IsTrue(sequence.AdvanceEntry(0.02f));
        Assert.IsFalse(sequence.AdvanceEntry(10));
        Assert.AreEqual(seconds, sequence.Age);
        sequence.Leave();
        Assert.IsTrue(sequence.Enter(true));
        Assert.AreEqual(1, sequence.Duration);
        Assert.AreEqual(0, sequence.Age);
    }

    [Test]
    public void EntryIgnoresInputAlreadyHeldUntilEmpty()
    {
        var sequence = new FinalChallengeSequence();
        sequence.Enter(false);
        sequence.ObserveGauge(0.5f);
        sequence.AdvanceEntry(3);
        sequence.ObserveGauge(0.9f);
        Assert.AreEqual(0, sequence.Gauge);
        sequence.ObserveGauge(0);
        sequence.ObserveGauge(0.1f);
        Assert.AreEqual(0.5f, sequence.Gauge, 0.001f);
    }

    [TestCase(0.15f, 0.5f, 0, 0, 0, 1, false, false)]
    [TestCase(0.45f, 1, 0.5f, 0, 0, 1, false, false)]
    [TestCase(0.75f, 1, 1, 0.5f, 0, 1, false, false)]
    [TestCase(1.05f, 1, 1, 1, 0.5f, 1, true, false)]
    [TestCase(1.3f, 1, 1, 1, 1, 0.5f, true, false)]
    [TestCase(1.4f, 1, 1, 1, 1, 0, false, true)]
    [TestCase(1.49f, 1, 1, 1, 1, 0, false, true)]
    [TestCase(1.5f, 1, 1, 1, 1, 0, false, true)]
    public void PresentationFollowsExistingFill(float seconds, float gauge, float energy,
        float rotation, float zoom, float ui, bool beat, bool silent)
    {
        var sequence = Ready();
        sequence.ObserveGauge(seconds / 1.5f);
        Assert.AreEqual(gauge, sequence.Gauge, 0.001f);
        Assert.AreEqual(energy, sequence.Energy, 0.001f);
        Assert.AreEqual(rotation, sequence.Rotation, 0.001f);
        Assert.AreEqual(zoom, sequence.Zoom, 0.001f);
        Assert.AreEqual(ui, sequence.Surroundings, 0.001f);
        Assert.AreEqual(beat, sequence.Heartbeat);
        Assert.AreEqual(silent, sequence.Silent);
    }

    [Test]
    public void SimpleReleaseAllowsImmediateRetryWithoutEntry()
    {
        var sequence = Ready();
        sequence.ObserveGauge(1.49f / 1.5f);
        sequence.ObserveGauge(0);
        AssertRestored(sequence);
        Assert.IsFalse(sequence.Enter(false));
        Assert.IsFalse(sequence.Entering);
        sequence.ObserveGauge(0.2f);
        Assert.AreEqual(0.3f, sequence.ChargeSeconds, 0.001f);
    }

    [TestCase(true)]
    [TestCase(false)]
    public void ImmediatePressAfterCancelRequiresObservedReset(bool gaugeCleared)
    {
        var sequence = Ready();
        sequence.ObserveGauge(0.99f);
        sequence.Interrupt(gaugeCleared);
        AssertRestored(sequence);

        // 취소와 다음 누름 사이에 빈 게이지를 그리는 프레임이 없는 경우
        sequence.ObserveGauge(0.7f);
        Assert.AreEqual(gaugeCleared ? 1f : 0f, sequence.Gauge);
        Assert.AreEqual(gaugeCleared, sequence.Heartbeat);
        Assert.IsFalse(sequence.Entering);
    }

    [TestCase(0.7f)]
    [TestCase(0.99f)]
    public void InterruptRejectsStaleGaugeAndLeaveClearsEffects(float fill)
    {
        var sequence = Ready();
        sequence.ObserveGauge(fill);
        sequence.Interrupt();
        sequence.Interrupt();
        sequence.ObserveGauge(fill);
        AssertRestored(sequence);
        Assert.IsFalse(sequence.Enter(true));
        sequence.ObserveGauge(0);
        sequence.ObserveGauge(fill);
        Assert.Greater(sequence.Zoom, 0);
        sequence.Leave();
        sequence.ObserveGauge(fill);
        AssertRestored(sequence);
        Assert.IsFalse(sequence.Active);
    }

    [TestCase(true, false)]
    [TestCase(false, false)]
    [TestCase(true, true)]
    [TestCase(false, true)]
    public void FinalStrikeStartsOnNextFrameRegardlessOfResponseOrder(bool beforeUpdate, bool interrupted)
    {
        var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.GameObject>("Assets/02_Prefab/GameFlow/FinalChallenge.prefab");
        var root = UnityEngine.Object.Instantiate(prefab);
        try
        {
            var impact = root.GetComponent<FinalImpactView>();
            var feel = root.AddComponent<GameFeelView>();
            var requests = new RequestStatusManager();
            var buffs = new BuffUseCase(new BuffManager(requests, new BuffTimer(() => 0)));
            const System.Reflection.BindingFlags Flags =
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            typeof(FinalImpactView).GetField("_requests", Flags).SetValue(impact, requests);
            typeof(FinalImpactView).GetField("_buffs", Flags).SetValue(impact, buffs);
            void Call(object view, string method, params object[] args) =>
                view.GetType().GetMethod(method, Flags).Invoke(view, args);
            var result = new EnhanceResultDto
            {
                IsFinal = true,
                IsCleared = true,
                InitialResult = "success",
                LevelBefore = 99,
                LevelAfter = 100,
                Evolution = new EnhanceEvolutionDto { FirstReachedIndices = System.Array.Empty<int>() },
                Special = new EnhanceSpecialDto { Boundaries = System.Array.Empty<int>() }
            };
            var diff = new EquipmentEvolutionDiff(EquipmentTestData.CreateResolver(), 99, 100);
            var plan = new EnhancePresentationPlan(result, diff, 0);
            int start = UnityEngine.Time.frameCount;
            var effects = new PlayEnhanceEffectUseCase(null, null, null, null, null, null);
            effects.StrikeRequested += request => Call(impact, "Begin", request);
            effects.WaitForFinalStrikeAsync = impact.WaitForStrikeAsync;
            var strike = effects.StrikeAsync(plan);
            Call(feel, "Play", new GameFeelPlan(EnhanceFeelInput.Create(plan, "run", "hit", 99)));
            var clock = (FinalImpactClock)typeof(GameFeelView).GetField("_finalClock", Flags).GetValue(feel);
            // 편집기 포커스와 무관하게 시작 프레임의 순서만 비교한다.
            clock.Advance(0, true);
            for (int i = 0; i < 10; i++)
            {
                if (i > 0 || beforeUpdate)
                {
                    Call(feel, "AdvanceFrame", start + i, 0.1f, true);
                }
                Call(impact, "AdvanceFrame", start + i, 0.1f, true);
                Assert.AreEqual(i * 0.1f, clock.Age, 0.0001f);
                Assert.IsTrue(impact.IsStriking);
                Assert.IsTrue(requests.IsInputLocked);
                Assert.AreEqual(UniTaskStatus.Pending, strike.Status);
            }

            // +99 표시가 남아야 하는 마지막 0.1초를 탭 이탈이나 복귀 프레임으로 채우지 않는다.
            int frame = start + 10;
            if (interrupted)
            {
                Call(impact, "OnApplicationFocus", false);
                Call(impact, "AdvanceFrame", frame++, 5f, false);
                Call(impact, "OnApplicationFocus", true);
                Call(impact, "AdvanceFrame", frame++, 5f, true);
                Assert.AreEqual(UniTaskStatus.Pending, strike.Status);
                Assert.IsTrue(requests.IsInputLocked);
            }
            else
            {
                Call(feel, "AdvanceFrame", frame, 0.1f, true);
                Assert.AreEqual(1, clock.Age, 0.0001f);
            }
            Call(impact, "AdvanceFrame", frame, 0.1f, true);
            Assert.AreEqual(UniTaskStatus.Succeeded, strike.Status);
            strike.GetAwaiter().GetResult();
            Assert.IsFalse(impact.IsStriking);
            Assert.IsFalse(requests.IsInputLocked);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    private static FinalChallengeSequence Ready()
    {
        var sequence = new FinalChallengeSequence();
        sequence.Enter(true);
        sequence.AdvanceEntry(1);
        sequence.ObserveGauge(0);
        return sequence;
    }

    private static void AssertRestored(FinalChallengeSequence sequence)
    {
        Assert.AreEqual(0, sequence.Gauge);
        Assert.AreEqual(0, sequence.Energy);
        Assert.AreEqual(0, sequence.Rotation);
        Assert.AreEqual(0, sequence.Zoom);
        Assert.AreEqual(1, sequence.Surroundings);
        Assert.IsFalse(sequence.Heartbeat);
        Assert.IsFalse(sequence.Silent);
    }
}
