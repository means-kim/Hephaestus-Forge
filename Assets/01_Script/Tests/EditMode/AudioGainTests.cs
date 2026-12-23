using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

public class AudioGainTests
{
    private const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic;
    private readonly List<Object> _created = new();

    [TearDown]
    public void Clean()
    {
        AudioListener.volume = 1;
        foreach (var item in _created)
        {
            Object.DestroyImmediate(item);
        }
        _created.Clear();
    }

    [TestCase("SE01_Hammer_01", AudioGainGroup.Enhance)]
    [TestCase("SE11_ComboEnd", AudioGainGroup.Enhance)]
    [TestCase("SE32_Swing", AudioGainGroup.Enhance)]
    [TestCase("SE12_Click", AudioGainGroup.Ui)]
    [TestCase("SE14_03_Pause", AudioGainGroup.Ui)]
    [TestCase("SE15_Book", AudioGainGroup.General)]
    [TestCase("SE29_FinalHit", AudioGainGroup.General)]
    [TestCase("VO01_Hephaestus_01", AudioGainGroup.Dialogue)]
    [TestCase("MU06_Ending", AudioGainGroup.Music)]
    [TestCase("AM05_Cool", AudioGainGroup.Ambience)]
    [TestCase(null, AudioGainGroup.General)]
    public void ClipIdDecidesGain(string clip, AudioGainGroup expected) =>
        Assert.AreEqual(expected, AudioGainRule.FromClip(clip));

    [Test]
    public void GainMultipliesOriginalVolumeOnlyOnce()
    {
        var button = CreateSource("SE12_Click");
        var hammer = CreateSource(null);
        hammer.gameObject.AddComponent<EnhanceResultEffectView>();
        var view = Create("Channels").AddComponent<AudioChannelView>();
        view.Initialize(new AudioPreferenceUseCase(new AudioPreferenceManager(new DefaultPreferences())));
        var late = CreateSource(null);
        for (int i = 0; i < 3; i++)
        {
            AudioChannelView.Match(button);
            AudioChannelView.Match(hammer);
            AudioChannelView.Match(late);
        }
        Assert.AreEqual(0.325f, button.volume, 0.001f);
        Assert.AreEqual(0.5f, hammer.volume, 0.001f);
        Assert.AreEqual(0.4f, late.volume, 0.001f);
        Assert.AreEqual(0.8f, AudioListener.volume, 0.001f);

        // 재생마다 이득을 넣는 재생기의 소스에는 다시 곱하지 않는다.
        var clip = AudioClip.Create("SE14_Panel", 8, 1, 8000, false);
        _created.Add(clip);
        AudioPreferenceTests.PlayEffect(view, clip);
        Assert.AreEqual(1f, view.GetComponent<AudioSource>().volume, 0.001f);
    }

    [Test]
    public void PauseFiltersOnlyMusicAndRestores()
    {
        var forge = CreateSource("MU01_Forge").gameObject.AddComponent<ForgeMusicView>();
        var final = CreateSource("MU04_Final");
        var effect = CreateSource("SE29_FinalHit");
        var fixedFilter = CreateSource("MU06_Ending").gameObject.AddComponent<AudioLowPassFilter>();
        fixedFilter.cutoffFrequency = 900;
        for (int i = 0; i < 2; i++)
        {
            forge.SetPaused(true);
            Advance(0.15f);
            Check(6957);
            Advance(0.15f);
            Check(2200);
            forge.SetPaused(false);
            Advance(0.15f);
            Check(6957);
            Advance(0.15f);
            Assert.IsFalse(forge.GetComponent<AudioLowPassFilter>().enabled);
            Assert.IsFalse(final.GetComponent<AudioLowPassFilter>().enabled);
        }
        Assert.IsTrue(effect.GetComponent<AudioLowPassFilter>() == null);
        Assert.AreEqual(900, fixedFilter.cutoffFrequency, 0.1f);

        void Advance(float delta) =>
            typeof(ForgeMusicView).GetMethod("Advance", Fields).Invoke(forge, new object[] { delta });

        void Check(float cutoff)
        {
            foreach (var host in new[] { forge.gameObject, final.gameObject })
            {
                var filter = host.GetComponent<AudioLowPassFilter>();
                Assert.IsTrue(filter.enabled);
                Assert.AreEqual(cutoff, filter.cutoffFrequency, 1f);
            }
        }
    }

    private GameObject Create(string name)
    {
        var item = new GameObject(name);
        _created.Add(item);
        return item;
    }

    private AudioSource CreateSource(string clipName)
    {
        var source = Create("Source").AddComponent<AudioSource>();
        source.volume = 0.5f;
        if (clipName != null)
        {
            source.clip = AudioClip.Create(clipName, 8, 1, 8000, false);
            _created.Add(source.clip);
        }
        return source;
    }

    private sealed class DefaultPreferences : AudioPreferenceRepository
    {
        public override bool Load(AudioChannel channel) => true;
    }
}
