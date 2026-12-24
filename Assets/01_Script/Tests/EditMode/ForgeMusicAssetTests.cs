using System.Linq;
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

    // 전환 도중 다시 바뀌어도 공간마다 소스는 하나이고, 전환이 끝나면 한 루프만 남는다.
    [Test]
    public void SpaceChangesLeaveOnlyOneAmbienceLoop()
    {
        var host = new GameObject("Ambience");
        var clips = new[] { "AM01_FireLoop", "AM04_Lava", "AM07_Sanctum" }
            .Select(name => AudioClip.Create(name, 8, 1, 8000, false)).ToArray();
        try
        {
            var ambience = new ForgeAmbience();
            void Show(int stage, bool animate = true) =>
                ambience.Show(host, stage, animate, 0.4f, clips[0], clips[1], clips[2]);
            void Check(float fire, float lava, float sanctum)
            {
                var levels = new[] { fire, lava, sanctum };
                for (int i = 0; i < clips.Length; i++)
                {
                    var playing = host.GetComponents<AudioSource>().Where(source => source.clip == clips[i]).ToArray();
                    Assert.AreEqual(levels[i] > 0 ? 1 : 0, playing.Length, clips[i].name);
                    if (playing.Length > 0)
                    {
                        Assert.AreEqual(levels[i] * 0.4f, playing[0].volume, 0.001f, clips[i].name);
                    }
                }
            }

            Show(3, false);
            Check(1, 0, 0);
            Show(5);
            ambience.Advance(0.36f, 0.4f);
            Check(0.5f, 0.5f, 0);
            // 용암으로 바뀌는 도중 신전으로 넘어간다.
            Show(6);
            ambience.Advance(0.18f, 0.4f);
            Check(0.25f, 0.25f, 0.25f);
            // 같은 신전 공간의 다음 단계는 루프를 다시 시작하지 않는다.
            Show(7);
            ambience.Advance(0.72f, 0.4f);
            Check(0, 0, 1);
            Assert.AreEqual(3, host.GetComponents<AudioSource>().Length);
            Show(8);
            ambience.Advance(0.72f, 0.4f);
            Check(0, 0, 0);
        }
        finally
        {
            Object.DestroyImmediate(host);
            foreach (var clip in clips)
            {
                Object.DestroyImmediate(clip);
            }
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
