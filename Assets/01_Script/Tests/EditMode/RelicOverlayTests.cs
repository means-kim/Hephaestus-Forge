using System.Collections;
using System.Reflection;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

public class RelicOverlayTests
{
    [TestCase(false, true, 0, false)]
    [TestCase(false, false, 0, true)]
    [TestCase(true, true, 1, true)]
    [TestCase(true, true, 2, false)]
    public void LastShieldReservesOnlyDissolveWithinVoiceLimit(bool depleted, bool common, int voices, bool expected)
    {
        var changes = new RelicActionDto
        {
            Events = new[] { new RelicEventDto { SlotIndex = 2, RelicId = "R11", Type = "protect" } },
            Removed = depleted ? new[] { new RelicEventDto { SlotIndex = 2, RelicId = "R11", Reason = "depleted" } } : null
        };
        var cue = RelicEffectCue.ForSlot(changes, new EnhanceProtectionDto { RelicId = "R11", Type = "full" }, 2);
        Assert.AreEqual(expected, cue.CanPlaySound(common, voices));
    }

    [UnityTest]
    public IEnumerator InheritanceClearsPreviousProtectionOnUnchangedRelic() => WithOverlay(async (view, icon, copy, artwork) =>
    {
        var protection = new EnhanceProtectionDto { RelicId = "R11", SlotIndex = 0, Type = "full" };
        var events = new RelicActionDto
        {
            Events = new[] { new RelicEventDto { SlotIndex = 0, RelicId = "R11", Type = "protect" } }
        };
        var status = new RequestStatusManager();
        var cue = RelicEffectCue.ForSlot(events, protection, 0);
        var pending = view.PlayAsync(cue, icon, Grade(), null, "R11", status);
        Assert.IsTrue(status.IsInputLocked);
        var result = new EnhanceResultDto
        {
            IsFinal = true,
            InitialResult = "destroy",
            IsDestroyed = true,
            InheritedLevel = 49,
            NewEquipmentId = System.Guid.NewGuid()
        };
        var bar = view.transform.root.GetComponentInChildren<RelicBarView>(true);
        bar.PlayResult(new EnhancePresentationPlan(result, null, 0));
        Assert.IsFalse(status.IsInputLocked);
        Assert.IsNull(copy.sprite);
        Assert.Greater(artwork.alpha, 0f);
        await pending;
        Assert.IsFalse(copy.enabled);
    });

    [UnityTest]
    public IEnumerator ReplacingAcquiredInstanceRestoresSlotBeforeNextFrame() => WithOverlay(async (view, icon, copy, artwork) =>
    {
        var original = new UserRelicDto { RelicId = "R11", InstanceId = "old" };
        view.RefreshOwner(original);
        float alpha = artwork.alpha;
        var pending = view.AcquireAsync(icon, Grade(), null, "custom-key");
        view.RefreshOwner(new UserRelicDto { RelicId = "R11", InstanceId = "old" });
        Assert.AreSame(icon, copy.sprite);
        Assert.AreEqual(0f, artwork.alpha);

        view.RefreshOwner(new UserRelicDto { RelicId = "R11", InstanceId = "new" });
        Assert.IsNull(copy.sprite);
        Assert.AreEqual(alpha, artwork.alpha);
        Assert.IsTrue(await pending.SuppressCancellationThrow());
    });

    [UnityTest]
    public IEnumerator MissingLayerAtAcquisitionEndCancelsHandoff() => WithOverlay(async (view, icon, copy, artwork) =>
    {
        var grade = Grade();
        grade.AcquireDuration = 0.000001m;
        float alpha = artwork.alpha;
        var pending = view.AcquireAsync(icon, grade, null, "R11");
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        typeof(RelicEffectView).GetField("_shield", flags).SetValue(view, null);

        Assert.IsTrue(await pending.SuppressCancellationThrow());
        Assert.IsNull(copy.sprite);
        Assert.AreEqual(alpha, artwork.alpha);
    });

    [UnityTest]
    public IEnumerator LastProtectionSurvivesEmptySlotButNotItsNextOwner() => WithOverlay(async (view, icon, copy, artwork) =>
    {
        var changes = new RelicActionDto
        {
            Events = new[] { new RelicEventDto { SlotIndex = 0, RelicId = "R11", Type = "protect" } },
            Removed = new[] { new RelicEventDto { SlotIndex = 0, RelicId = "R11", Reason = "depleted" } }
        };
        var cue = RelicEffectCue.ForSlot(changes, new EnhanceProtectionDto { RelicId = "R11", Type = "full" }, 0);
        var status = new RequestStatusManager();
        view.RefreshOwner(new UserRelicDto { RelicId = "R11", InstanceId = "old" });
        float alpha = artwork.alpha;
        var pending = view.PlayAsync(cue, icon, Grade(), null, "R11", status);
        view.RefreshOwner(null);
        Assert.IsTrue(status.IsInputLocked);
        Assert.AreSame(icon, copy.sprite);

        view.RefreshOwner(new UserRelicDto { RelicId = "R11", InstanceId = "new" });
        Assert.IsFalse(status.IsInputLocked);
        Assert.AreEqual(alpha, artwork.alpha);
        await pending;
        Assert.IsFalse(copy.enabled);
        Assert.IsNull(copy.sprite);
    });

    private static RelicGradeDto Grade() => new() { Grade = "rare", AcquireDuration = 0.5m, ColorHex = "#ffffff" };

    private static IEnumerator WithOverlay(System.Func<RelicEffectView, Sprite, Image, CanvasGroup, UniTask> run)
    {
        return UniTask.ToCoroutine(async () =>
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/02_Prefab/Relic/RelicBar.prefab");
            var catalog = AssetDatabase.LoadAssetAtPath<RelicAssetCatalog>("Assets/07_Data/Relic/RelicAssetCatalog.asset");
            var root = Object.Instantiate(prefab);
            try
            {
                var view = root.GetComponentInChildren<RelicEffectView>(true);
                const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
                var type = typeof(RelicEffectView);
                type.GetMethod("Awake", flags).Invoke(view, null);
                var copy = (Image)type.GetField("_copy", flags).GetValue(view);
                var artwork = (CanvasGroup)type.GetField("_slotArtwork", flags).GetValue(view);
                Assert.IsTrue(view.isActiveAndEnabled);
                Assert.Greater(artwork.alpha, 0f);
                await run(view, catalog.GetIcon("R11"), copy, artwork);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        });
    }

    [Test]
    public void DisablingIncompleteLayerReleasesOnlyItsProtectionLock()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/02_Prefab/Relic/RelicBar.prefab");
        var root = Object.Instantiate(prefab);
        try
        {
            var view = root.GetComponentInChildren<RelicEffectView>(true);
            const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.NonPublic |
                System.Reflection.BindingFlags.Instance;
            var type = typeof(RelicEffectView);
            type.GetMethod("Awake", flags).Invoke(view, null);
            var status = new RequestStatusManager();
            using (status.LockInput())
            {
                type.GetField("_protectionLock", flags).SetValue(view, status.LockInput());
                type.GetField("_shield", flags).SetValue(view, null);
                type.GetMethod("OnDisable", flags).Invoke(view, null);
                Assert.IsTrue(status.IsInputLocked);
            }
            Assert.IsFalse(status.IsInputLocked);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    [Test]
    public void MissingAssetKeyUsesOriginalRelicIdForAllSlotsAndEffects()
    {
        var catalog = AssetDatabase.LoadAssetAtPath<RelicAssetCatalog>("Assets/07_Data/Relic/RelicAssetCatalog.asset");
        for (int n = 1; n <= 20; n++)
        {
            string id = $"R{n:00}";
            var expected = catalog.GetIcon(id);
            Assert.IsNotNull(expected, id);
            Assert.AreEqual(expected, catalog.GetIcon("missing", id));
            Assert.AreEqual(expected, catalog.GetIcon(null, id));
        }

        Assert.AreEqual(catalog.GetIcon("R01"), catalog.GetIcon("R01", "R02"));
        Assert.IsNull(catalog.GetIcon("missing", "R21"));
    }

    [Test]
    public void SwappingAmplifierAndTargetHighlightsBothEndsOfUnchangedLine()
    {
        var current = Pair(0, "R02");
        var preview = Pair(1, "R02");
        Assert.IsTrue(RelicConnections.HasLine(current, 0));
        Assert.IsTrue(RelicConnections.HasLine(preview, 0));
        Assert.IsTrue(RelicConnections.IsAffected(current, preview, 0));
        Assert.IsTrue(RelicConnections.IsAffected(current, preview, 1));
        Assert.IsFalse(RelicConnections.IsAffected(current, preview, 2));
        Assert.IsFalse(RelicConnections.IsAffected(current, null, 0));
    }

    [Test]
    public void SameLineWithNewTargetIsDifferentFromUnrelatedMove()
    {
        var current = Pair(0, "R01");
        var changed = Pair(0, "R03");
        Assert.IsTrue(RelicConnections.IsAffected(current, changed, 1));
        Assert.IsFalse(RelicConnections.IsAffected(current, Pair(0, "R01"), 1));
        Assert.IsFalse(RelicConnections.IsAffected(current, changed, 4));
    }

    [TestCase("common", 6)]
    [TestCase("rare", 12)]
    [TestCase("legendary", 18)]
    public void SparksRiseAndFragmentsFallFromTheSameOrigin(string grade, int count)
    {
        Assert.AreEqual(count, RelicOverlayBurst.Count(grade));
        for (int i = 0; i < count; i++)
        {
            Assert.AreEqual(Vector2.zero, RelicOverlayBurst.Offset(i, 0, false));
            Assert.AreEqual(Vector2.zero, RelicOverlayBurst.Offset(i, 0, true));
            Assert.Less(RelicOverlayBurst.Offset(i, 1, true).y, RelicOverlayBurst.Offset(i, 1, false).y);
        }
    }

    [Test]
    public void LastFreeEnhanceShowsActivationBeforeDepletion()
    {
        var changes = new RelicActionDto
        {
            Events = new[]
            {
                new RelicEventDto { SlotIndex = 4, RelicId = "R08", Type = "consume" },
                new RelicEventDto { SlotIndex = 4, RelicId = "R08", Type = "free_enhance" }
            },
            Removed = new[] { new RelicEventDto { SlotIndex = 4, RelicId = "R08", Reason = "depleted" } }
        };
        var cue = RelicEffectCue.ForSlot(changes, null, 4);
        Assert.AreEqual("무료 강화", cue.Message);
        Assert.IsTrue(cue.Depleted);
        Assert.IsTrue(cue.Consumed);
        Assert.IsFalse(cue.IsProtection);
    }

    private static RelicStatSummary Pair(int amplifierIndex, string target)
    {
        return new RelicStatSummary(new[]
        {
            new UserRelicDto { RelicId = "R15", SlotIndex = amplifierIndex, Multiplier = 1m },
            new UserRelicDto { RelicId = target, SlotIndex = 1 - amplifierIndex, Multiplier = 1.75m }
        });
    }
}
