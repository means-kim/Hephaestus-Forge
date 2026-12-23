using System;
using UnityEngine;

// 타격과 공개 사이에 화면이 닫히거나 다음 타격이 오면 이전 결과를 버린다.
public class EnhanceSoundPlayback
{
    private EnhancePresentationPlan _pending;

    public bool Strike(EnhancePresentationPlan plan)
    {
        if (_pending == plan)
        {
            return false;
        }

        _pending = plan;
        return true;
    }

    public void Cancel() => _pending = null;

    public bool Reveal(EnhancePresentationPlan plan, EnhanceEffectCatalog catalog, Action<AudioClip> play)
    {
        if (_pending != plan)
        {
            return false;
        }

        _pending = null;
        AudioClip result = catalog.Get(plan).Sound;
        AudioClip combo = catalog.GetComboSound(plan.ComboEffectTier);
        PlayDistinct(result);
        if (combo != result)
        {
            PlayDistinct(combo);
        }

        return true;

        void PlayDistinct(AudioClip clip)
        {
            if (clip != null && clip != catalog.StrikeSound)
            {
                play(clip);
            }
        }
    }
}
