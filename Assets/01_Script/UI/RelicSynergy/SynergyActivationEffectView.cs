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
    private CanvasGroup _blockingOverlay;
    private Vector3 _headingRest;
    private Vector3[] _badgeRest;
    private Color[] _glowRest;
    private Color _waveColor;
    private Vector3 _waveRest;

    private void Awake()
    {
        if (!HasTargets())
        {
            Clear();
            return;
        }

        _headingRest = _heading.transform.localScale;
        _badgeRest = _badges.Select(badge => badge.transform.localScale).ToArray();
        _glowRest = _slotGlows.Select(glow => glow.color).ToArray();
        _waveColor = _wave.color;
        _waveRest = _wave.transform.localScale;
        Clear();
    }

    private bool HasTargets()
    {
        if (_heading == null || _wave == null)
        {
            return false;
        }
        if (_badges == null || _slotGlows == null)
        {
            return false;
        }
        if (_badgeRest != null && _badgeRest.Length != _badges.Length)
        {
            return false;
        }
        if (_glowRest != null && _glowRest.Length != _slotGlows.Length)
        {
            return false;
        }
        return Array.TrueForAll(_badges, badge => badge != null) &&
            Array.TrueForAll(_slotGlows, glow => glow != null);
    }

    public async UniTask PlayAsync(SynergyVisualCatalog catalog, SynergyDto[] rules, float duration, UserRelicDto[] slots)
    {
        if (!isActiveAndEnabled || duration <= 0f)
        {
            return;
        }

        int version = ++_version;
        Clear();
        if (_overlay == null || _badgeRest == null)
        {
            return;
        }
        if (!HasTargets() || rules.Length > _badges.Length)
        {
            return;
        }
        try
        {
            _blockingOverlay = _overlay;
            _blockingOverlay.blocksRaycasts = true;
            _heading.text = rules.Length > 1 ? "이중 시너지!" : "시너지 완성!";
            for (int i = 0; i < rules.Length; i++)
            {
                var rule = rules[i];
                _badges[i].Show(catalog, rule, false);
            }

            foreach (var slot in slots)
            {
                if (slot.SlotIndex < 0 || slot.SlotIndex >= _slotGlows.Length)
                {
                    continue;
                }

                var owner = Array.Find(rules, rule => rule.RequiredRelicIds.Contains(slot.RelicId));
                if (owner != null)
                {
                    var glow = _slotGlows[slot.SlotIndex];
                    glow.color = Theme(owner);
                    glow.enabled = true;
                }
            }

            var waveColor = rules.Length == 1 ? Theme(rules[0]) : Color.white;
            bool played = false;
            bool stopped = false;
            for (float elapsed = 0; elapsed < duration; elapsed += Time.unscaledDeltaTime)
            {
                var frame = new SynergyActivationFrame(elapsed, duration);
                Draw(frame, waveColor);
                if (frame.AccentStarted && !played)
                {
                    played = true;
                    if (!frame.AccentFinished)
                    {
                        PlayAccents(rules);
                    }
                }

                if (frame.AccentFinished && !stopped)
                {
                    stopped = true;
                    StopAccents();
                }

                await UniTask.NextFrame();
                if (version != _version)
                {
                    throw new OperationCanceledException();
                }
                if (!HasTargets())
                {
                    return;
                }
                if (_blockingOverlay == null || _blockingOverlay != _overlay)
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

    private static Color Theme(SynergyDto rule)
    {
        return ColorUtility.TryParseHtmlString(rule.ThemeColor, out var color) ? color : Color.white;
    }

    private void Draw(SynergyActivationFrame frame, Color waveColor)
    {
        _overlay.alpha = frame.Overlay;
        float scale = Mathf.SmoothStep(0f, 1f, frame.Title);
        _heading.transform.localScale = _headingRest * scale;
        for (int i = 0; i < _badges.Length; i++)
        {
            _badges[i].transform.localScale = _badgeRest[i] * scale;
        }

        foreach (var glow in _slotGlows)
        {
            var color = glow.color;
            color.a = frame.Glow;
            glow.color = color;
        }

        _wave.transform.localScale = _waveRest * (0.4f + frame.Wave);
        waveColor.a = Mathf.Clamp01(frame.Wave * 10f) * (1f - frame.Wave);
        _wave.color = waveColor;
    }

    private void PlayAccents(SynergyDto[] rules)
    {
        foreach (var rule in rules)
        {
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
    }

    private void OnDisable() => CancelPlayback();

    internal void CancelPlayback()
    {
        _version++;
        Clear();
    }

    private void Clear()
    {
        // 연출 도중 참조가 교체되어도 처음 입력을 막은 그룹을 해제한다.
        var overlay = _blockingOverlay != null ? _blockingOverlay : _overlay;
        _blockingOverlay = null;
        if (overlay != null)
        {
            overlay.blocksRaycasts = false;
            overlay.alpha = 0;
        }
        StopAccents();
        if (_badgeRest == null || !HasTargets())
        {
            return;
        }

        _heading.transform.localScale = _headingRest;
        _wave.color = _waveColor;
        _wave.transform.localScale = _waveRest;
        for (int i = 0; i < _badges.Length; i++)
        {
            _badges[i].transform.localScale = _badgeRest[i];
            _badges[i].gameObject.SetActive(false);
        }

        for (int i = 0; i < _slotGlows.Length; i++)
        {
            _slotGlows[i].color = _glowRest[i];
            _slotGlows[i].enabled = false;
        }
    }

    private void StopAccents()
    {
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
