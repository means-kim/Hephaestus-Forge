using System;
using UnityEngine;

// 소리 설정과 탭 이탈을 AudioSource.mute로만 적용한다.
// 연출이 저장하고 되돌리는 volume과 AudioListener.volume은 건드리지 않고, 재생 위치도 유지한다.
public sealed class AudioChannelView : MonoBehaviour
{
    private AudioPreferenceUseCase _preferences;
    private bool _unfocused;
    private bool _paused;
    private bool _muting;

    public void Initialize(AudioPreferenceUseCase preferences)
    {
        if (_preferences != null)
        {
            throw new InvalidOperationException("이미 연결된 소리 설정입니다.");
        }
        _preferences = preferences;
        _preferences.Changed += Apply;
        Apply();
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
        bool music = IsMuted(AudioChannel.Music);
        bool effects = IsMuted(AudioChannel.Effects);
        bool ambience = IsMuted(AudioChannel.Ambience);
        foreach (var source in FindObjectsByType<AudioSource>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var clip = source.clip;
            source.mute = AudioChannelRule.FromClip(clip == null ? null : clip.name) switch
            {
                AudioChannel.Music => music,
                AudioChannel.Ambience => ambience,
                _ => effects
            };
        }
    }

    private bool IsMuted(AudioChannel channel)
    {
        bool away = _unfocused || _paused;
        bool muted = away || !_preferences.IsEnabled(channel);
        _muting |= muted;
        return muted;
    }

    private void OnDestroy()
    {
        if (_preferences != null)
        {
            _preferences.Changed -= Apply;
        }
    }
}
