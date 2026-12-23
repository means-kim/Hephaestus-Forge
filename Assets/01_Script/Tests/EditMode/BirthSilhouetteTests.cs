using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public class BirthSilhouetteTests
{
    [TestCase(0f, 0)]
    [TestCase(4.8f, 0)]
    [TestCase(4.93f, 64)]
    [TestCase(5.06f, 128)]
    [TestCase(5.18f, 192)]
    [TestCase(5.3f, 255)]
    [TestCase(9f, 255)]
    public void 초심_실루엣은_마스크_네_단계로_지워진다(float seconds, int expected)
    {
        Assert.AreEqual(expected / 255f, BirthSilhouette.Threshold(seconds), 0.0001f);
    }

    [Test]
    public void 소멸_머티리얼은_원본_마스크와_셰이더를_쓴다()
    {
        var material = AssetDatabase.LoadAssetAtPath<Material>("Assets/07_Data/Equipment/BirthDissolve.mat");
        Assert.AreEqual("HephaestusForge/BirthDissolve", material.shader.name);
        Assert.IsTrue(material.shader.isSupported);
        Assert.AreEqual("MK06_Dissolve", material.GetTexture("_MaskTex").name);
    }
}
