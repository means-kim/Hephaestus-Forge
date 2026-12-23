using System;
using System.Collections.Generic;
using UnityEngine;

// 한 번의 휘두르기와 그 결과에 같은 음원은 한 번만 쓴다.
public class EnhanceSoundPlayback
{
    private readonly HashSet<AudioClip> _played = new();
    private EnhancePresentationPlan _current;
    private EnhancePresentationPlan _overtaken;
    private bool _revealed;
    private AudioClip _last;
    private AudioClip _strike;

    public AudioClip Strike => _strike;

    public bool BeginSwing(EnhancePresentationPlan plan, EnhanceEffectCatalog catalog, Action stop, Action<AudioClip> play)
    {
        if (_current == plan)
        {
            return false;
        }
        // 같은 응답을 다시 역직렬화하면 객체는 달라도 요청 ID는 그대로다.
        if (!string.IsNullOrEmpty(plan.RequestId) && _current?.RequestId == plan.RequestId)
        {
            return false;
        }

        stop();
        _overtaken = _revealed ? null : _current;
        _current = plan;
        _revealed = false;
        _played.Clear();
        // 타격음이 휘두르기에도 지정된 경우 접촉 순간을 우선한다.
        _strike = plan.Result.IsFinal ? catalog.FinalStrike : catalog.NextStrike(_last);
        if (!plan.Result.IsFinal && catalog.SwingSound != _strike)
        {
            PlayOnce(catalog.SwingSound, play);
        }

        return true;
    }

    public void Cancel()
    {
        _current = null;
        _overtaken = null;
        _played.Clear();
    }

    // 공개 전에 다음 타격이 시작된 결과인지 한 번만 알려 준다. 소리는 새 타격이 쓰므로 화면에만 보여 준다.
    public bool TakeOvertaken(EnhancePresentationPlan plan)
    {
        if (_overtaken != plan)
        {
            return false;
        }

        _overtaken = null;
        return true;
    }

    public bool Reveal(EnhancePresentationPlan plan, EnhanceEffectCatalog catalog, Action<AudioClip> play)
    {
        if (_current != plan || _revealed)
        {
            return false;
        }

        _revealed = true;
        PlayOnce(_strike, play);
        if (plan.Result.IsFinal)
        {
            return true;
        }

        _last = _strike;
        PlayOnce(catalog.Resolve(plan).Sound, play);
        PlayOnce(plan.BreakCombo ? catalog.ComboEnd : catalog.GetComboSound(plan.EntryTier), play);
        return true;
    }

    private void PlayOnce(AudioClip clip, Action<AudioClip> play)
    {
        if (clip != null && _played.Add(clip))
        {
            play(clip);
        }
    }
}
