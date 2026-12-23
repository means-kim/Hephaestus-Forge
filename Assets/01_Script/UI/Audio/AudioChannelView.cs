using System;
using System.Collections.Generic;
using UnityEngine;

// 소리 설정과 탭 이탈을 AudioSource.mute로만 적용한다.
// 연출이 저장하고 되돌리는 volume과 AudioListener.volume은 건드리지 않고, 재생 위치도 유지한다.
// 같은 프레임의 다른 LateUpdate에서 시작한 소리까지 맞추도록 가장 늦게 실행한다.
[DefaultExecutionOrder(32000)]
public sealed class AudioChannelView : MonoBehaviour
{
    private static readonly AudioChannel[] Channels = (AudioChannel[])Enum.GetValues(typeof(AudioChannel));

    private readonly HashSet<AudioSource> _leveled = new();
    private AudioMixSettings _settings;
    private AudioPreferenceUseCase _preferences;
    private bool _unfocused;
    private bool _paused;
    private bool _muting;
    private float _originalVolume;

    public void Initialize(AudioPreferenceUseCase preferences)
    {
        if (_preferences != null)
        {
            throw new InvalidOperationException("이미 연결된 소리 설정입니다.");
        }
        _preferences = preferences;
        _preferences.Changed += Apply;
        ApplyLevels(AudioMixSettings.Load());
        Apply();
    }

    // 새로 만들었거나 클립을 바꾼 소스는 재생하기 전에 부른다. LateUpdate를 기다리면 앞부분이 들릴 수 있다.
    // 클립마다 이득을 직접 넣는 재생기는 ownsGain으로 음소거만 맞춘다.
    public static void Match(AudioSource source, bool ownsGain = false)
    {
        var view = FindFirstObjectByType<AudioChannelView>();
        if (view != null && view._preferences != null)
        {
            view.Apply(source);
            if (!ownsGain)
            {
                view.ApplyLevel(source);
            }
        }
    }

    private void OnApplicationFocus(bool focused)
    {
        _unfocused = !focused;
        Apply();
    }

    private void OnApplicationPause(bool paused)
    {
        _paused = paused;
        Apply();
    }

    // 효과음 소스는 첫 재생 때 만들어지고 클립도 바뀐다. 끈 소리가 있는 동안에만 매 프레임 다시 맞춘다.
    private void LateUpdate()
    {
        if (_muting)
        {
            Apply();
        }
    }

    private void Apply()
    {
        if (_preferences == null)
        {
            return;
        }
        _muting = false;
        foreach (var channel in Channels)
        {
            _muting |= IsMuted(channel);
        }
        foreach (var source in FindObjectsByType<AudioSource>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            Apply(source);
        }
    }

    private void Apply(AudioSource source)
    {
        var clip = source.clip;
        source.mute = IsMuted(AudioChannelRule.FromClip(clip == null ? null : clip.name));
    }

    private bool IsMuted(AudioChannel channel)
    {
        bool away = _unfocused || _paused;
        return away || !_preferences.IsEnabled(channel);
    }

    private void OnDestroy()
    {
        if (_preferences != null)
        {
            _preferences.Changed -= Apply;
            AudioListener.volume = _originalVolume;
        }
    }

    // 화면들이 음량을 기억하기 전에 한 번만 곱한다. 이후 연출의 저장·복원은 이 값을 기준으로 한다.
    // 환경음 소스는 재생할 때 만들어지므로 ForgeMusicView가 이득을 넣는다.
    private void ApplyLevels(AudioMixSettings settings)
    {
        _settings = settings;
        _originalVolume = AudioListener.volume;
        AudioListener.volume = settings.Master;
        foreach (var source in FindObjectsByType<AudioSource>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            ApplyLevel(source);
        }
    }

    // 소스를 다시 쓰거나 매번 맞춰도 이득은 처음 한 번만 곱한다.
    private void ApplyLevel(AudioSource source)
    {
        var group = FindGroup(source);
        if (group != AudioGainGroup.Ambience && _leveled.Add(source))
        {
            source.volume *= _settings.GainOf(group);
        }
    }

    private static AudioGainGroup FindGroup(AudioSource source)
    {
        var clip = source.clip;
        if (clip != null)
        {
            return AudioGainRule.FromClip(clip.name);
        }
        // 클립을 비워 두고 여러 강화음을 내는 소스는 화면으로 구분한다.
        return source.GetComponentInParent<EnhanceResultEffectView>(true) != null
            ? AudioGainGroup.Enhance : AudioGainGroup.General;
    }
}
