using System;
using UnityEngine;

// 소리 설정과 탭 이탈을 AudioSource.mute로만 적용한다.
// 연출이 저장하고 되돌리는 volume과 AudioListener.volume은 건드리지 않고, 재생 위치도 유지한다.
// 같은 프레임의 다른 LateUpdate에서 시작한 소리까지 맞추도록 가장 늦게 실행한다.
[DefaultExecutionOrder(32000)]
public sealed class AudioChannelView : MonoBehaviour
{
    private static readonly AudioChannel[] Channels = (AudioChannel[])Enum.GetValues(typeof(AudioChannel));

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

    // 새로 만들었거나 클립을 바꾼 소스는 재생하기 전에 부른다. LateUpdate를 기다리면 앞부분이 들릴 수 있다.
    public static void Match(AudioSource source)
    {
        var view = FindFirstObjectByType<AudioChannelView>();
        if (view != null && view._preferences != null)
        {
            view.Apply(source);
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
        }
    }
}
