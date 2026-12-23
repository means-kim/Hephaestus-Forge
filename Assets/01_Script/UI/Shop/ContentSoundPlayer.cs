using UnityEngine;

// 화면마다 첫 효과음에만 전용 소스를 만든다. 음악의 음량과 재생 상태는 건드리지 않는다.
internal sealed class ContentSoundPlayer
{
    private AudioSource _source;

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
            AudioChannelView.Match(_source);
        }
        _source.PlayOneShot(clip);
    }

    public void Stop()
    {
        if (_source != null)
        {
            _source.Stop();
        }
    }
}
