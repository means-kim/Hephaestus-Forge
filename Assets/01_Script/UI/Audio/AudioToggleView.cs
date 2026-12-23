using System;
using UnityEngine;
using UnityEngine.UI;

// 타이틀과 일시정지에 하나씩 붙인다. 어느 쪽에서 바꿔도 두 화면의 표시가 같다.
public sealed class AudioToggleView : MonoBehaviour
{
    [SerializeField] private Toggle _music;
    [SerializeField] private Toggle _effects;
    [SerializeField] private Toggle _ambience;
    private AudioPreferenceUseCase _preferences;

    public void Initialize(AudioPreferenceUseCase preferences)
    {
        if (_preferences != null)
        {
            throw new InvalidOperationException("이미 연결된 소리 설정입니다.");
        }
        _preferences = preferences;
        _music.onValueChanged.AddListener(SetMusic);
        _effects.onValueChanged.AddListener(SetEffects);
        _ambience.onValueChanged.AddListener(SetAmbience);
        Connect(_music, null, _effects);
        Connect(_effects, _music, _ambience);
        Connect(_ambience, _effects, null);
        _preferences.Changed += Draw;
        Draw();
    }

    private void Connect(Toggle toggle, Toggle left, Toggle right)
    {
        toggle.gameObject.AddComponent<AudioToggleNavigation>().Connect(left, right, transform.parent);
        if (toggle.targetGraphic != null)
        {
            toggle.gameObject.AddComponent<AudioToggleFocus>().Connect(toggle.targetGraphic);
        }
    }

    private void SetMusic(bool enabled) => _preferences.Set(AudioChannel.Music, enabled);
    private void SetEffects(bool enabled) => _preferences.Set(AudioChannel.Effects, enabled);
    private void SetAmbience(bool enabled) => _preferences.Set(AudioChannel.Ambience, enabled);

    // 화면이 꺼져 있어도 값을 맞춰 두어 다음에 열 때 바로 일치한다.
    private void Draw()
    {
        _music.SetIsOnWithoutNotify(_preferences.IsEnabled(AudioChannel.Music));
        _effects.SetIsOnWithoutNotify(_preferences.IsEnabled(AudioChannel.Effects));
        _ambience.SetIsOnWithoutNotify(_preferences.IsEnabled(AudioChannel.Ambience));
    }

    private void OnDestroy()
    {
        if (_preferences == null)
        {
            return;
        }
        _preferences.Changed -= Draw;
        if (_music != null)
        {
            _music.onValueChanged.RemoveListener(SetMusic);
        }
        if (_effects != null)
        {
            _effects.onValueChanged.RemoveListener(SetEffects);
        }
        if (_ambience != null)
        {
            _ambience.onValueChanged.RemoveListener(SetAmbience);
        }
    }
}
