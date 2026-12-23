using System.Collections.Generic;
using UnityEngine;

// 일시정지 동안 음악과 환경음의 고음을 덜어 낸다. 다 돌아오면 필터를 꺼서 원래 소리로 만든다.
public sealed class AudioLowPass
{
    // AudioLowPassFilter가 받는 최댓값. 이 값에서는 소리가 거의 바뀌지 않는다.
    private const float OpenHz = 22000;

    private readonly float _cutoffHz;
    private readonly float _seconds;
    private readonly List<AudioLowPassFilter> _filters = new();
    private readonly AudioFade _open = new();

    public AudioLowPass(float cutoffHz, float seconds)
    {
        _cutoffHz = cutoffHz;
        _seconds = seconds;
    }

    // 필터는 오브젝트 단위로 걸린다. 이미 필터가 있는 오브젝트는 그 설정을 따른다.
    public void Collect(GameObject forge)
    {
        if (forge.TryGetComponent<AudioSource>(out _))
        {
            Add(forge);
        }
        foreach (var source in Object.FindObjectsByType<AudioSource>(
            FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var clip = source.clip;
            if (clip != null && AudioChannelRule.FromClip(clip.name) != AudioChannel.Effects)
            {
                Add(source.gameObject);
            }
        }
    }

    private void Add(GameObject host)
    {
        if (host.GetComponent<AudioLowPassFilter>() != null)
        {
            return;
        }
        var filter = host.AddComponent<AudioLowPassFilter>();
        if (filter == null)
        {
            return;
        }
        filter.enabled = false;
        _filters.Add(filter);
    }

    public void Advance(bool active, float delta)
    {
        float target = active ? 0 : 1;
        if (_open.Level == target)
        {
            return;
        }
        _open.Advance(target, delta, _seconds);
        // 귀에는 주파수의 비율로 들리므로 비율이 고르게 바뀌도록 옮긴다.
        float cutoff = _cutoffHz * Mathf.Pow(OpenHz / _cutoffHz, _open.Level);
        foreach (var filter in _filters)
        {
            if (filter != null)
            {
                filter.cutoffFrequency = cutoff;
                filter.enabled = _open.Level < 1;
            }
        }
    }

    public void Snap(bool active) => Advance(active, _seconds);
}
