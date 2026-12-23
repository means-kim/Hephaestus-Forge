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
    public void ComboFrameFollowsTextWidthBehindTheLabel()
    {
        var root = new GameObject("Info", typeof(RectTransform));
        try
        {
            var view = root.AddComponent<EnhanceInfoView>();
            var label = new GameObject("ComboText", typeof(RectTransform)).AddComponent<TMPro.TextMeshProUGUI>();
            label.transform.SetParent(root.transform, false);
            label.font = AssetDatabase.LoadAssetAtPath<TMPro.TMP_FontAsset>(
                "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
            label.fontSize = 38;
            label.rectTransform.sizeDelta = new Vector2(400, 50);
            label.rectTransform.anchoredPosition = new Vector2(780, 340);
            const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance |
                System.Reflection.BindingFlags.NonPublic;
            typeof(EnhanceInfoView).GetField("_comboText", flags).SetValue(view, label);
            var visible = typeof(EnhanceInfoView).GetField("_hasCombo", flags);
            visible.SetValue(view, true);
            var catalog = AssetDatabase.LoadAssetAtPath<GameFeelArtCatalog>("Assets/07_Data/GameFeelArtCatalog.asset");
            label.text = EnhanceText.GetCombo(1);
            view.SetComboArt(catalog);
            var backdrop = (RectTransform)root.transform.Find("ComboBackdrop");
            Assert.Less(backdrop.GetSiblingIndex(), label.transform.GetSiblingIndex());
            Assert.AreEqual(label.rectTransform.anchoredPosition, backdrop.anchoredPosition);
            var frame = backdrop.Find("UI26").GetComponent<Image>();
            Assert.IsFalse(frame.raycastTarget);
            float first = frame.rectTransform.rect.width;
            Assert.Greater(first * 2 / 3, label.preferredWidth);
            label.text = EnhanceText.GetCombo(10);
            typeof(EnhanceInfoView).GetField("_tier", flags).SetValue(view, ComboTier.Platinum);
            view.SetComboArt(catalog);
            Assert.Greater(frame.rectTransform.rect.width, first);
            Assert.Greater(frame.rectTransform.rect.width * 2 / 3, label.preferredWidth);
            Assert.AreEqual(2, root.transform.childCount);
            var laurel = backdrop.Find("UI27").GetComponent<Image>();
            Assert.IsFalse(laurel.raycastTarget);
            visible.SetValue(view, false);
            view.SetComboArt(catalog);
            Assert.IsFalse(frame.enabled);
            Assert.IsFalse(laurel.enabled);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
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
