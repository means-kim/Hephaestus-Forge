using System;
using System.Linq;
using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class SynergyActivationEffectView : MonoBehaviour
{
    [Serializable]
    private class Accent
    {
        public string Id;
        public ParticleSystem Particles;
        public AudioClip Sound;
    }

    [SerializeField] private CanvasGroup _overlay;
    [SerializeField] private TMP_Text _heading;
    [SerializeField] private SynergyBadgeView[] _badges;
    [SerializeField] private Image[] _slotGlows;
    [SerializeField] private Image _wave;
    [SerializeField] private AudioSource _audio;
    [SerializeField] private Accent[] _accents = Array.Empty<Accent>();

    private int _version;
    private Vector3 _rest;
    private Vector3 _waveRest;

    private void Awake()
    {
        _rest = _overlay.transform.localScale;
        _waveRest = _wave.transform.localScale;
        Clear();
    }

    public async UniTask PlayAsync(SynergyVisualCatalog catalog, SynergyDto[] rules, float duration, UserRelicDto[] slots)
    {
        if (!isActiveAndEnabled || duration <= 0f)
        {
            return;
        }

        int version = ++_version;
        Clear();
        try
        {
            _overlay.blocksRaycasts = true;
            _heading.text = rules.Length > 1 ? "이중 시너지!" : "시너지 완성!";
            _wave.sprite = catalog.Get("UI18");
            for (int i = 0; i < rules.Length; i++)
            {
                var rule = rules[i];
                _badges[i].Show(catalog, rule, false);
                var accent = Array.Find(_accents, item => item.Id == rule.SynergyId);
                if (accent?.Particles != null)
                {
                    accent.Particles.Play();
                }

                if (_audio != null && accent?.Sound != null)
                {
                    _audio.PlayOneShot(accent.Sound);
                }
            }

            foreach (var slot in slots)
            {
                if (slot.SlotIndex >= 0 && slot.SlotIndex < _slotGlows.Length)
                {
                    _slotGlows[slot.SlotIndex].enabled = rules.Any(rule => rule.RequiredRelicIds.Contains(slot.RelicId));
                }
            }

            for (float elapsed = 0; elapsed < duration; elapsed += Time.unscaledDeltaTime)
            {
                float t = elapsed / duration;
                _overlay.alpha = Mathf.Clamp01(Mathf.Min(t * 8f, (1f - t) * 5f));
                _overlay.transform.localScale = _rest * (1f + 0.12f * Mathf.Sin(t * 12f) * (1f - t));
                _wave.transform.localScale = _waveRest * (0.4f + t);
                _wave.color = new Color(1, 1, 1, 1f - t);
                await UniTask.NextFrame();
                if (version != _version)
                {
                    return;
                }
            }
        }
        finally
        {
            if (version == _version)
            {
                Clear();
            }
        }
    }

    private void OnDisable()
    {
        _version++;
        Clear();
    }

    private void Clear()
    {
        _overlay.alpha = 0;
        _overlay.blocksRaycasts = false;
        _overlay.transform.localScale = _rest;
        _wave.transform.localScale = _waveRest;
        foreach (var badge in _badges)
        {
            badge.gameObject.SetActive(false);
        }

        foreach (var glow in _slotGlows)
        {
            glow.enabled = false;
        }

        foreach (var accent in _accents)
        {
            if (accent.Particles != null)
            {
                accent.Particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }

        if (_audio != null)
        {
            _audio.Stop();
        }
    }
}
