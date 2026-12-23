using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public class CommonUiVisualTests
{
    [TestCase(CommonUiArt.Panel, "UI01_Panel")]
    [TestCase(CommonUiArt.Dialog, "UI02_Dialog")]
    [TestCase(CommonUiArt.Tip, "UI03_Tip")]
    [TestCase(CommonUiArt.Plate, "UI04_Plate")]
    [TestCase(CommonUiArt.Default, "UI05_Default")]
    [TestCase(CommonUiArt.Enhance, "UI06_Enhance")]
    [TestCase(CommonUiArt.Sale, "UI07_Sale")]
    [TestCase(CommonUiArt.Confirm, "UI08_Confirm")]
    [TestCase(CommonUiArt.Cancel, "UI09_Cancel")]
    [TestCase(CommonUiArt.Risk, "UI10_Risk")]
    [TestCase(CommonUiArt.Square, "UI11_Square")]
    [TestCase(CommonUiArt.Tab, "UI12_Tab")]
    [TestCase(CommonUiArt.Equip, "UI13_Equip")]
    [TestCase(CommonUiArt.Relic1, "UI14_Relic_1")]
    [TestCase(CommonUiArt.Relic2, "UI14_Relic_2")]
    [TestCase(CommonUiArt.Relic3, "UI14_Relic_3")]
    [TestCase(CommonUiArt.Buff1, "UI15_Buff_1")]
    [TestCase(CommonUiArt.Buff2, "UI15_Buff_2")]
    [TestCase(CommonUiArt.Buff3, "UI15_Buff_3")]
    [TestCase(CommonUiArt.Buff4, "UI15_Buff_4")]
    [TestCase(CommonUiArt.Buff5, "UI15_Buff_5")]
    [TestCase(CommonUiArt.Seal, "UI16_Seal")]
    [TestCase(CommonUiArt.Codex, "UI17_Codex")]
    [TestCase(CommonUiArt.Selected, "UI18_Selected")]
    [TestCase(CommonUiArt.GaugeBase, "UI19_GaugeBase")]
    [TestCase(CommonUiArt.GaugeFill, "UI20_GaugeFill")]
    [TestCase(CommonUiArt.Badge, "UI21_Badge")]
    [TestCase(CommonUiArt.Key, "UI22_Key")]
    [TestCase(CommonUiArt.Rule, "UI23_Rule")]
    [TestCase(CommonUiArt.Gold, "CO01_Gold")]
    [TestCase(CommonUiArt.Ether, "CO02_Ether")]
    [TestCase(CommonUiArt.Track, "UI24_Track")]
    [TestCase(CommonUiArt.Handle, "UI24_Handle")]
    public void CatalogMapsExpectedPointSprite(CommonUiArt key, string expectedName)
    {
        var catalog = AssetDatabase.LoadAssetAtPath<CommonUiCatalog>("Assets/07_Data/Currency/CommonUiCatalog.asset");
        Assert.That(catalog, Is.Not.Null);
        Sprite sprite = catalog.Get(key);
        Assert.That(sprite, Is.Not.Null);
        Assert.That(sprite.name, Is.EqualTo(expectedName));
        Assert.That(sprite.texture.filterMode, Is.EqualTo(FilterMode.Point));
        if ((int)key <= (int)CommonUiArt.Risk)
        {
            Assert.That(sprite.border, Is.Not.EqualTo(Vector4.zero));
        }
    }
}
