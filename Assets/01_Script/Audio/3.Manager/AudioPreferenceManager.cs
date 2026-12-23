using System;

// 타이틀과 일시정지가 함께 보는 소리 설정이다.
public class AudioPreferenceManager
{
    private readonly AudioPreferenceRepository _repository;
    private readonly bool[] _enabled;

    public AudioPreferenceManager(AudioPreferenceRepository repository)
    {
        _repository = repository;
        var channels = (AudioChannel[])Enum.GetValues(typeof(AudioChannel));
        _enabled = new bool[channels.Length];
        foreach (var channel in channels)
        {
            _enabled[(int)channel] = repository.Load(channel);
        }
    }

    public event Action Changed;

    public bool IsEnabled(AudioChannel channel) => _enabled[(int)channel];

    public void Set(AudioChannel channel, bool enabled)
    {
        if (IsEnabled(channel) == enabled)
        {
            return;
        }
        _enabled[(int)channel] = enabled;
        _repository.Save(channel, enabled);
        Changed?.Invoke();
    }
}
