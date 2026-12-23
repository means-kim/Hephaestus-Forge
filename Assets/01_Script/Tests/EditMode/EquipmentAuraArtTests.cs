using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public class EquipmentAuraArtTests
{
    private const string Folder = "Assets/07_Data/Equipment/";

    [TestCase(9, null)]
    [TestCase(10, "FX21")]
    [TestCase(11, null)]
    [TestCase(14, null)]
    [TestCase(15, "FX22")]
    [TestCase(16, null)]
    [TestCase(20, null)]
    public void 마법진은_전설과_신화의_첫_단계에만_있다(int arrival, string expected)
    {
        Assert.AreEqual(expected, EquipmentEvolutionDiff.CircleId(arrival));
    }

    [Test]
    public void 상승_에너지는_오르며_양_끝에서_사라진다()
    {
        (Vector2 bottom, float start) = EquipmentAuraArt.Rise(0, 0);
        (Vector2 middle, float peak) = EquipmentAuraArt.Rise(0.8f, 0);
        (_, float end) = EquipmentAuraArt.Rise(1.599f, 0);
        Assert.AreEqual(0, start, 0.01f);
        Assert.AreEqual(1, peak, 0.01f);
        Assert.AreEqual(0, end, 0.01f);
        Assert.Greater(middle.y, bottom.y);
        Assert.AreEqual(bottom.x, middle.x);
    }

    [TestCase(0f, 0f)]
    [TestCase(0.4f, 1f)]
    [TestCase(1f, 0f)]
    public void 마법진은_강조_시간_안에서_끝난다(float ratio, float expected)
    {
        Assert.AreEqual(expected, EvolutionEffectView.CircleAlpha(ratio), 0.0001f);
    }

    [Test]
    public void 검신_흐름_머티리얼은_원본_마스크와_셰이더를_쓴다()
    {
        var material = AssetDatabase.LoadAssetAtPath<Material>("Assets/07_Data/Equipment/EnergyFlow.mat");
        Assert.AreEqual("HephaestusForge/EnergyFlow", material.shader.name);
        Assert.IsTrue(material.shader.isSupported);
        Assert.AreEqual("MK05_EnergyFlow", material.GetTexture("_MaskTex").name);
    }

    [TestCase("equipment_001", 0, 0)]
    [TestCase("equipment_005", 10, -10)]
    [TestCase("equipment_008", 6, -6)]
    [TestCase("equipment_019", 4, -4)]
    public void 검신_흐름은_장비별_보정값을_쓴다(string key, float x, float y)
    {
        var catalog = AssetDatabase.LoadAssetAtPath<EquipmentVisualCatalog>($"{Folder}EquipmentVisualCatalog.asset");
        Assert.AreEqual(new Vector2(x, y), catalog.GetEquipment(key).FlowOffset);
        Assert.AreEqual("EnergyFlow", catalog.FlowMaterial.name);
    }
}
