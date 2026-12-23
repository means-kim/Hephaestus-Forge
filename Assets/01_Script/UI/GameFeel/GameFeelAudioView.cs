using System;
using UnityEngine;

// 기존 결과음에서 소유권을 넘긴 키만 지정한다. SE01과 슬롯 음원은 해당 화면이 유지한다.
public sealed class GameFeelAudioView : MonoBehaviour
{
    [Serializable]
    private struct Cue
    {
        public string Key;
        public AudioClip Clip;
    }

    [SerializeField] private AudioSource _source;
    [SerializeField] private Cue[] _sounds = Array.Empty<Cue>();

    public void Play(string key)
    {
        if (_source == null || string.IsNullOrEmpty(key))
        {
            return;
        }
        foreach (var cue in _sounds)
        {
            if (cue.Key == key && cue.Clip != null)
            {
                _source.PlayOneShot(cue.Clip);
                return;
            }
        }
    }

    private void OnDisable() => Clear();

    public void Clear()
    {
        if (_source != null)
        {
            _source.Stop();
        }
    }
}
