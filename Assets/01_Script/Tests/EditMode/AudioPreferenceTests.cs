using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

public class AudioPreferenceTests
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

    [TestCase("MU01_Title", AudioChannel.Music)]
    [TestCase("AM05_Cool", AudioChannel.Ambience)]
    [TestCase("SE01_Hammer_01", AudioChannel.Effects)]
    [TestCase("VO01_Talk", AudioChannel.Effects)]
    [TestCase(null, AudioChannel.Effects)]
    public void ClipIdDecidesChannel(string clip, AudioChannel expected) =>
        Assert.AreEqual(expected, AudioChannelRule.FromClip(clip));

    [Test]
    public void EachChannelIsSavedAloneAndRestored()
    {
        var store = new MemoryPreferences();
        var preferences = new AudioPreferenceManager(store);
        Assert.IsTrue(preferences.IsEnabled(AudioChannel.Music));
        Assert.IsTrue(preferences.IsEnabled(AudioChannel.Effects));
        Assert.IsTrue(preferences.IsEnabled(AudioChannel.Ambience));
        preferences.Set(AudioChannel.Effects, true);
        Assert.AreEqual(0, store.Saves);

        preferences.Set(AudioChannel.Ambience, false);
        var restored = new AudioPreferenceManager(store);
        Assert.AreEqual(1, store.Saves);
        Assert.IsTrue(restored.IsEnabled(AudioChannel.Music));
        Assert.IsTrue(restored.IsEnabled(AudioChannel.Effects));
        Assert.IsFalse(restored.IsEnabled(AudioChannel.Ambience));
    }

    [Test]
    public void TitleAndPauseShowTheSameSwitches()
    {
        var useCase = new AudioPreferenceUseCase(new AudioPreferenceManager(new MemoryPreferences()));
        var title = CreateToggles(useCase);
        var pause = CreateToggles(useCase);
        pause[0].transform.parent.gameObject.SetActive(false);

        title[0].isOn = false;
        CheckToggles(pause, false, true, true);
        pause[2].isOn = false;
        CheckToggles(title, false, true, false);
        title[0].isOn = true;
        CheckToggles(pause, true, true, false);
    }

    [Test]
    public void SwitchesAndFocusMuteWithoutChangingVolume()
    {
        var useCase = new AudioPreferenceUseCase(new AudioPreferenceManager(new MemoryPreferences()));
        var music = CreateSource("MU01_Title");
        var effect = CreateSource("SE01_Hammer_01");
        var ambience = CreateSource("AM01_FireLoop");
        var view = Create("Channels").AddComponent<AudioChannelView>();
        view.Initialize(useCase);

        useCase.Set(AudioChannel.Effects, false);
        CheckMute(false, true, false);
        // 끈 뒤에 처음 만들어진 효과음도 같은 프레임에 꺼진다.
        var late = Create("Late").AddComponent<AudioSource>();
        Call(view, "LateUpdate");
        Assert.IsTrue(late.mute);

        Call(view, "OnApplicationFocus", false);
        Call(view, "OnApplicationPause", true);
        CheckMute(true, true, true);
        Call(view, "OnApplicationFocus", true);
        CheckMute(true, true, true);
        Call(view, "OnApplicationPause", false);
        CheckMute(false, true, false);
        useCase.Set(AudioChannel.Effects, true);
        CheckMute(false, false, false);
        Assert.IsFalse(late.mute);

        void CheckMute(bool musicMuted, bool effectMuted, bool ambienceMuted)
        {
            Assert.AreEqual(musicMuted, music.mute);
            Assert.AreEqual(effectMuted, effect.mute);
            Assert.AreEqual(ambienceMuted, ambience.mute);
            // 음악은 시작할 때 묶음 이득 0.45를 한 번만 곱한다.
            Assert.AreEqual(0.315f, music.volume, 0.001f);
            Assert.AreEqual(0.8f, AudioListener.volume, 0.001f);
            Assert.AreEqual(0.7f, effect.volume, 0.001f);
            Assert.AreEqual(0.7f, ambience.volume, 0.001f);
        }
    }

    [TestCase(true)]
    [TestCase(false)]
    public void PauseKeepsVolumeAndShopDuck(bool shopFirst)
    {
        var view = Create("Music").AddComponent<ForgeMusicView>();
        object Field(string key) => typeof(ForgeMusicView).GetField(key, Fields).GetValue(view);
        var track = view.gameObject.AddComponent<AudioSource>();
        ((AudioSource[])Field("_playing"))[0] = track;
        ((float[])Field("_volumes"))[0] = 0.8f;
        ((ForgeMusicMix)Field("_mix")).Show(1, false);
        var fire = AudioClip.Create("AM01_FireLoop", 8, 1, 8000, false);
        _created.Add(fire);
        ((ForgeAmbience)Field("_ambience")).Show(view.gameObject, 1, false, 1, fire, null, null);
        var loop = view.GetComponents<AudioSource>()[1];

        view.SetShopOpen(true);
        Check(0.4f);
        // 상점 0.5배와 일시정지 0.4배는 곱하지 않고 더 큰 감소만 쓴다.
        view.SetPaused(true);
        Check(0.32f);
        if (shopFirst)
        {
            view.SetShopOpen(false);
            Check(0.32f);
            view.SetPaused(false);
        }
        else
        {
            view.SetPaused(false);
            Check(0.4f);
            view.SetShopOpen(false);
        }
        Check(0.8f);

        void Check(float music)
        {
            typeof(ForgeMusicView).GetMethod("Advance", Fields).Invoke(view, new object[] { 0.3f });
            Assert.AreEqual(music, track.volume, 0.001f);
            Assert.AreEqual(0.4f, loop.volume, 0.001f);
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
        var clip = AudioClip.Create(clipName, 8, 1, 8000, false);
        _created.Add(clip);
        var source = Create(clipName).AddComponent<AudioSource>();
        source.clip = clip;
        source.volume = 0.7f;
        return source;
    }

    private Toggle[] CreateToggles(AudioPreferenceUseCase useCase)
    {
        var root = Create("Toggles");
        var view = root.AddComponent<AudioToggleView>();
        var keys = new[] { "_music", "_effects", "_ambience" };
        var toggles = new Toggle[keys.Length];
        for (int i = 0; i < keys.Length; i++)
        {
            var item = new GameObject(keys[i]);
            item.transform.SetParent(root.transform);
            toggles[i] = item.AddComponent<Toggle>();
            typeof(AudioToggleView).GetField(keys[i], Fields).SetValue(view, toggles[i]);
        }
        view.Initialize(useCase);
        return toggles;
    }

    private static void CheckToggles(Toggle[] toggles, params bool[] expected)
    {
        for (int i = 0; i < expected.Length; i++)
        {
            Assert.AreEqual(expected[i], toggles[i].isOn);
        }
    }

    private static void Call(AudioChannelView view, string method, params object[] args) =>
        typeof(AudioChannelView).GetMethod(method, Fields).Invoke(view, args);

    private sealed class MemoryPreferences : AudioPreferenceRepository
    {
        private readonly Dictionary<AudioChannel, bool> _values = new();
        public int Saves { get; private set; }

        public override bool Load(AudioChannel channel) => !_values.TryGetValue(channel, out bool enabled) || enabled;

        public override void Save(AudioChannel channel, bool enabled)
        {
            _values[channel] = enabled;
            Saves++;
        }
    }
}
