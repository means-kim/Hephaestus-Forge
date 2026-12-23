using System;

public class AudioPreferenceUseCase
{
    private readonly AudioPreferenceManager _preferences;

    public AudioPreferenceUseCase(AudioPreferenceManager preferences)
    {
        _preferences = preferences;
    }

    public event Action Changed
    {
        add => _preferences.Changed += value;
        remove => _preferences.Changed -= value;
    }

    public bool IsEnabled(AudioChannel channel) => _preferences.IsEnabled(channel);

    public void Set(AudioChannel channel, bool enabled) => _preferences.Set(channel, enabled);
}
