using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

public class ForgeArtTests
{
    [TestCase(typeof(HammerView))]
    [TestCase(typeof(EnhanceResultEffectView))]
    [TestCase(typeof(BuffDestructionView))]
    [TestCase(typeof(EvolutionEffectView))]
    [TestCase(typeof(SellEffectView))]
    public void AssignmentUsesOneSerializedCatalog(System.Type view)
    {
        var field = view.GetField("_gameFeelArt", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        Assert.NotNull(field);
        Assert.AreEqual(typeof(GameFeelArtCatalog), field.FieldType);
        Assert.IsTrue(field.IsDefined(typeof(SerializeField), false));
    }

    [TestCase(EnhanceImpact.Slip, "FX18")]
    [TestCase(EnhanceImpact.GreatSuccess, "SS06")]
    [TestCase(EnhanceImpact.GreatFailure, "SS07")]
    [TestCase(EnhanceImpact.Protection, "SS09")]
    [TestCase(EnhanceImpact.Destruction, null)]
    public void OnlyBuffViewDrawsActualDestruction(EnhanceImpact impact, string expected)
    {
        Assert.AreEqual(expected, EnhanceResultEffectView.ResultArt(impact));
    }

    [Test]
    public void ComboSheetsUseCurrentEffectTier()
    {
        Assert.IsNull(EnhanceResultEffectView.ComboArt(0));
        Assert.IsNull(EnhanceResultEffectView.ComboArt(4));
        Assert.AreEqual("SS12", EnhanceResultEffectView.ComboArt(5));
        Assert.AreEqual("SS11", EnhanceResultEffectView.ComboArt(ComboTier.Platinum));
    }

    [Test]
    public void OneShotHidesAndReusesItsNonBlockingImage()
    {
        var catalog = AssetDatabase.LoadAssetAtPath<GameFeelArtCatalog>("Assets/07_Data/GameFeelArtCatalog.asset");
        var anchor = new GameObject("Contact", typeof(RectTransform)).GetComponent<RectTransform>();
        try
        {
            var layer = new ForgeArtLayer();
            var sheet = catalog.Find("SS05");
            layer.Draw(anchor, null, 0);
            layer.Draw(anchor, sheet, -0.01f);
            Assert.AreEqual(0, anchor.childCount);
            layer.Draw(anchor, sheet, 0);
            var image = anchor.GetComponentInChildren<Image>();
            Assert.AreSame(sheet.Frames[0], image.sprite);
            Assert.IsFalse(image.raycastTarget);
            layer.Draw(anchor, sheet, 0.2f);
            Assert.IsFalse(image.enabled);
            layer.Draw(anchor, sheet, 0.05f);
            Assert.AreSame(sheet.Frames[1], image.sprite);
            Assert.AreEqual(1, anchor.childCount);
            layer.Draw(anchor, null, 0);
            Assert.IsFalse(image.enabled);
        }
        finally
        {
            Object.DestroyImmediate(anchor.gameObject);
        }
    }
}
