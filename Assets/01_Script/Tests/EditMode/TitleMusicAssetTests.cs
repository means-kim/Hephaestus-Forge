using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public class TitleMusicAssetTests
{
    [Test]
    public void TitleOwnsLoopingMusicSeparateFromButtonFeedback()
    {
        var root = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/02_Prefab/GameFlow/Title.prefab");
        var clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/05_Audio/BGM/MU01_Title.wav");
        Assert.That(clip, Is.Not.Null);
        var title = new SerializedObject(root.GetComponent<TitleView>());
        var source = title.FindProperty("_music").objectReferenceValue as AudioSource;
        Assert.That(source, Is.Not.Null);
        Assert.That(source.gameObject, Is.EqualTo(root));
        Assert.That(source.enabled, Is.True);
        Assert.That(source.clip, Is.EqualTo(clip));
        Assert.That(source.loop, Is.True);
        Assert.That(source.playOnAwake, Is.False);
        Assert.That(source.spatialBlend, Is.Zero);
        Assert.That(source.volume, Is.EqualTo(1f));
        Assert.That(AudioChannelRule.FromClip(source.clip.name), Is.EqualTo(AudioChannel.Music));
        Assert.That(AudioGainRule.FromClip(source.clip.name), Is.EqualTo(AudioGainGroup.Music));

        foreach (var feedback in root.GetComponentsInChildren<TitleButtonFeedback>(true))
        {
            var click = new SerializedObject(feedback).FindProperty("_metal").objectReferenceValue;
            Assert.That(click, Is.Not.EqualTo(source));
        }
    }
}
