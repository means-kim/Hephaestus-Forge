using UnityEngine;

// 화면마다 첫 효과음에만 전용 소스를 만든다. 음악의 음량과 재생 상태는 건드리지 않는다.
internal sealed class ContentSoundPlayer
{
    private AudioSource _source;
    private AudioMixSettings _settings;

    public void Play(MonoBehaviour owner, AudioClip clip)
    {
        if (clip == null || owner == null || !owner.isActiveAndEnabled)
        {
            return;
        }
        if (_source == null)
        {
            _source = owner.gameObject.AddComponent<AudioSource>();
            _source.playOnAwake = false;
            _source.loop = false;
            _source.spatialBlend = 0;
            // 같은 오브젝트의 음악에 건 일시정지 필터를 받지 않는다.
            _source.bypassEffects = true;
            _settings = AudioMixSettings.Load();
            AudioChannelView.Match(_source, true);
        }
        // 한 소스가 UI음과 일반음을 함께 내므로 소스가 아니라 재생마다 이득을 넣는다.
        _source.PlayOneShot(clip, _settings.GainOf(AudioGainRule.FromClip(clip.name)));
    }

    public void Stop()
    {
        if (_source != null)
        {
            _source.Stop();
        }
    }
}
