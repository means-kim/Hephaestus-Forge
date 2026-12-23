using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public class ForgeMusicAssetTests
{
    [Test]
    public void AbsentClipsAndStoppedStageDoNotCreateSources()
    {
        var host = new GameObject("Ambience");
        try
        {
            var ambience = new ForgeAmbience();
            ambience.Show(host, 5, false, 1, null, null, null);
            ambience.Play(host, null, 1);
            ambience.Stop();
            var music = host.AddComponent<ForgeMusicView>();
            var fields = new SerializedObject(music);
            fields.FindProperty("_chain").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/05_Audio/Ambience/AM06_Chain.wav");
            Assert.That(fields.FindProperty("_chain").objectReferenceValue, Is.Not.Null);
            fields.ApplyModifiedPropertiesWithoutUndo();
            music.Stop();
            music.PlayChain();
            Assert.That(host.GetComponents<AudioSource>(), Is.Empty);
        }
        finally
        {
            Object.DestroyImmediate(host);
        }
    }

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
