using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public class ForgeMusicAssetTests
{
    [Test]
    public void LyreImportsAsOneMinuteLoopAndOccupiesOnlyFirstSlot()
    {
        var clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/05_Audio/BGM/Layers/MU02_01_Lyre.wav");
        Assert.IsNotNull(clip);
        Assert.That(clip.length, Is.EqualTo(60f).Within(0.1f));
        var layers = new AudioClip[ForgeMusicMix.LayerCount];
        layers[0] = clip;
        layers[7] = clip;
        CollectionAssert.AreEqual(new[] { 0 }, ForgeMusicMix.UniqueSlots(layers));
    }
}
