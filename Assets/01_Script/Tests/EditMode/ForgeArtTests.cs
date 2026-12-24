using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

public class ForgeArtTests
{
    [Test]
    public void MissingHeatMaskRestoresOriginalBackground()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/02_Prefab/GameFlow/ForgeStage.prefab");
        var instance = Object.Instantiate(prefab);
        try
        {
            var view = instance.GetComponent<ForgeStageView>();
            var fields = new SerializedObject(view);
            var background = (Image)fields.FindProperty("_background").objectReferenceValue;
            var original = background.material;
            view.ShowStage(5);
            Assert.AreNotSame(original, background.material);
            fields.Update();
            fields.FindProperty("_heatMask").objectReferenceValue = null;
            fields.ApplyModifiedPropertiesWithoutUndo();
            view.ShowStage(5);
            Assert.AreSame(original, background.material);
            Assert.That(background.sprite.name, Does.StartWith("BG05_"));
        }
        finally
        {
            Object.DestroyImmediate(instance);
        }
    }

    [Test]
    public void MissingSwordMasksLeaveOriginalArtVisible()
    {
        const string Folder = "Assets/07_Data/Equipment/";
        var catalog = Object.Instantiate(AssetDatabase.LoadAssetAtPath<EquipmentVisualCatalog>(Folder + "EquipmentVisualCatalog.asset"));
        var flow = new Material(catalog.FlowMaterial);
        var dissolve = new Material(AssetDatabase.LoadAssetAtPath<Material>(Folder + "BirthDissolve.mat"));
        var body = new GameObject("Body").AddComponent<SpriteRenderer>();
        var sword = new GameObject("Sword", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        try
        {
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/03_Sprite/Equipment/E01_RustSword.png");
            Assert.NotNull(sprite);
            body.sprite = sword.sprite = sprite;
            flow.SetTexture("_MaskTex", null);
            dissolve.SetTexture("_MaskTex", null);
            var fields = new SerializedObject(catalog);
            fields.FindProperty("_flowMaterial").objectReferenceValue = flow;
            fields.ApplyModifiedPropertiesWithoutUndo();
            var aura = new EquipmentAuraArt();
            aura.Equip(catalog, null, EquipmentGrade.Legendary, true);
            aura.Draw(body, Color.white, 1, 1);
            new BirthSilhouette().Draw(sword, dissolve, 4.8f);
            Assert.IsNull(body.transform.Find("MK05"));
            Assert.IsNull(sword.transform.Find("MK06"));
            Assert.AreSame(sprite, body.sprite);
            Assert.AreSame(sprite, sword.sprite);
        }
        finally
        {
            Object.DestroyImmediate(sword.gameObject);
            Object.DestroyImmediate(body.gameObject);
            Object.DestroyImmediate(catalog);
            Object.DestroyImmediate(flow);
            Object.DestroyImmediate(dissolve);
        }
    }

    [TestCase("GameFeel/SH08ImpactLight", true)]
    [TestCase("GameFlow/ForgeHeat", false)]
    public void ImpactLightsFollowOriginalRectsAndHideAfterContact(string shaderPath, bool supported)
    {
        var root = new GameObject("SH08");
        var view = root.AddComponent<ForgeImpactLightView>();
        const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance |
            System.Reflection.BindingFlags.NonPublic;
        var type = typeof(ForgeImpactLightView);
        void Set(string field, Object value) => type.GetField(field, flags).SetValue(view, value);
        Image Target(string name, string mask, string field)
        {
            var node = new GameObject(name, typeof(RectTransform), typeof(Image));
            node.transform.SetParent(root.transform, false);
            var image = node.GetComponent<Image>();
            image.sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"Assets/03_Sprite/Forge/{name}.png");
            Set(field, image);
            Set(field + "Mask", AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/03_Sprite/VFX/Masks/{mask}.png"));
            return image;
        }
        try
        {
            var anvil = Target("OBJ02_Anvil", "MK01_AnvilGlyph", "_anvil");
            var hammer = Target("OBJ01_Hammer", "MK02_HammerHeat", "_hammer");
            var shader = AssetDatabase.LoadAssetAtPath<Shader>($"Assets/01_Script/UI/{shaderPath}.shader");
            Assert.NotNull(shader);
            Set("_shader", shader);
            type.GetMethod("Awake", flags).Invoke(view, null);
            view.Draw(1f);
            if (!supported)
            {
                Assert.IsNull(anvil.GetComponentInChildren<RawImage>(true));
                Assert.IsNull(hammer.GetComponentInChildren<RawImage>(true));
                return;
            }
            foreach (var image in new[] { anvil, hammer })
            {
                var layer = image.GetComponentInChildren<RawImage>(true);
                Assert.NotNull(layer);
                Assert.IsTrue(layer.enabled);
                Assert.IsFalse(layer.raycastTarget);
                Assert.AreEqual(Vector2.zero, layer.rectTransform.offsetMin);
                Assert.AreEqual(Vector2.zero, layer.rectTransform.offsetMax);
                Assert.AreEqual(image.sprite.texture, layer.material.GetTexture("_ShapeTex"));
                Assert.AreEqual(image.sprite.rect.width, layer.texture.width);
                Assert.AreEqual(image.sprite.rect.height, layer.texture.height);
            }
            view.Draw(0f);
            Assert.IsFalse(anvil.GetComponentInChildren<RawImage>(true).enabled);
            Assert.IsFalse(hammer.GetComponentInChildren<RawImage>(true).enabled);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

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
