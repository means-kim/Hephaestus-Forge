using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public class RelicOverlayTests
{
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
