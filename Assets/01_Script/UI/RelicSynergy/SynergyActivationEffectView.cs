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
    [SerializeField] private RectTransform _slotRoot;
    [SerializeField] private Image[] _slotGlows;
    [SerializeField] private Image _wave;
    [SerializeField] private AudioSource _audio;
    [SerializeField] private Accent[] _accents = Array.Empty<Accent>();

    [SerializeField] private Image[] _links;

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

    public event Action<AudioDuckCause> DuckRequested;

    public async UniTask PlayAsync(SynergyVisualCatalog catalog, SynergyDto[] rules, float duration,
        UserRelicDto[] slots, string[] accentIds, SynergyChangeDto change)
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
        bool completed = false;
        try
        {
            _blockingOverlay = _overlay;
            _blockingOverlay.blocksRaycasts = true;
            _heading.text = SynergyDisplay.CompletionHeading(change);
            for (int i = 0; i < rules.Length; i++)
            {
                var rule = rules[i];
                _badges[i].ShowCompletion(catalog, rule, change);
            }

            // RelicSlotView.Index와 같은 형제 순서로 연결선 양 끝을 맞춘다.
            if (_slotRoot != null)
            {
                int count = Mathf.Min(_slotRoot.childCount, _slotGlows.Length);
                for (int i = 0; i < count; i++)
                {
                    _slotGlows[i].rectTransform.position = _slotRoot.GetChild(i).position;
                }
            }
            PrepareLinks(rules.Length * 2);
            int link = 0;
            foreach (var rule in rules)
            {
                Image prior = null;
                foreach (var slot in slots.Where(s => rule.RequiredRelicIds.Contains(s.RelicId)).OrderBy(s => s.SlotIndex))
                {
                    if (slot.SlotIndex < 0 || slot.SlotIndex >= _slotGlows.Length)
                    {
                        continue;
                    }
                    var current = _slotGlows[slot.SlotIndex];
                    if (prior != null && link < _links.Length)
                    {
                        Connect(_links[link++], prior, current, Theme(rule));
                    }
                    prior = current;
                }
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
            // 이중 완성도 배지와 음원 수에 관계없이 하나의 연출이다.
            if (rules.Length > 0 && accentIds.Length > 0)
            {
                DuckRequested?.Invoke(AudioDuckCause.Synergy);
            }
            bool played = false;
            bool stopped = false;
            for (float elapsed = 0; ; elapsed += Time.unscaledDeltaTime)
            {
                var frame = new SynergyActivationFrame(elapsed, duration);
                if (frame.AccentStarted && !played)
                {
                    played = true;
                    // 짧은 재활성에서 한 프레임이 강조 구간을 넘겨도 소리는 한 번 낸다.
                    PlayAccents(accentIds, !frame.AccentFinished);
                }
                if (elapsed >= duration)
                {
                    completed = true;
                    break;
                }

                Draw(frame, waveColor, duration, elapsed / duration, rules, accentIds);
                if (frame.AccentFinished && !stopped)
                {
                    stopped = true;
                    StopParticles();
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
                Clear(stopAudio: !completed);
            }
        }
    }

    private static Color Theme(SynergyDto rule)
    {
        return ColorUtility.TryParseHtmlString(rule.ThemeColor, out var color) ? color : Color.white;
    }

    // 기존 프리팹에 선이 없으면 겹쳐 완성되는 두 조합까지 한 번만 준비한다.
    private void PrepareLinks(int count)
    {
        int previous = _links?.Length ?? 0;
        if (previous >= count)
        {
            return;
        }
        Array.Resize(ref _links, count);
        for (int i = previous; i < count; i++)
        {
            var node = new GameObject("Connection", typeof(RectTransform));
            node.layer = _overlay.gameObject.layer;
            node.transform.SetParent(_overlay.transform, false);
            var line = node.AddComponent<Image>();
            line.rectTransform.sizeDelta = new Vector2(1, 4);
            line.raycastTarget = false;
            line.enabled = false;
            _links[i] = line;
        }
    }

    private static void Connect(Image line, Image first, Image second, Color color)
    {
        if (line == null)
        {
            return;
        }
        if (first == null || second == null)
        {
            return;
        }

        var rect = line.rectTransform;
        Vector3 start = rect.parent.InverseTransformPoint(first.transform.position);
        Vector3 end = rect.parent.InverseTransformPoint(second.transform.position);
        Vector3 delta = end - start;
        rect.localPosition = (start + end) / 2f;
        rect.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
        rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, delta.magnitude);
        line.color = color;
        line.raycastTarget = false;
        line.enabled = true;
    }

    private void Draw(SynergyActivationFrame frame, Color waveColor, float duration, float time,
        SynergyDto[] rules, string[] accentIds)
    {
        bool first = duration > 0.5f;
        if (_links != null)
        {
            foreach (var line in _links)
            {
                if (line != null && line.enabled)
                {
                    line.fillAmount = Mathf.InverseLerp(first ? 0.15f : 0f, 0.30f, time);
                    if (line.sprite == null)
                    {
                        line.rectTransform.localScale = new Vector3(line.fillAmount, 1, 1);
                    }
                    var tint = line.color;
                    tint.a = line.fillAmount * (1f - Mathf.InverseLerp(0.72f, 0.92f, time));
                    line.color = tint;
                }
            }
        }
        _overlay.alpha = frame.Overlay;
        float seal = Mathf.InverseLerp(0.3f, 0.42f, time) * (1f - Mathf.InverseLerp(0.75f, 0.9f, time));
        float scale = Mathf.SmoothStep(0f, 1f, frame.Title);
        _heading.transform.localScale = _headingRest * scale;
        for (int i = 0; i < _badges.Length; i++)
        {
            bool activated = i < rules.Length && Array.IndexOf(accentIds, rules[i].SynergyId) >= 0;
            float pulse = activated ? frame.SealPulse * (first ? 0.2f : 0.1f) : 0f;
            _badges[i].transform.localScale = _badgeRest[i] * (seal * (1f + pulse));
        }

        foreach (var glow in _slotGlows)
        {
            var color = glow.color;
            color.a = first ? frame.Glow : 0f;
            glow.color = color;
        }

        _wave.transform.localScale = _waveRest * (0.4f + frame.Wave);
        waveColor.a = first ? Mathf.Clamp01(frame.Wave * 10f) * (1f - frame.Wave) : 0f;
        _wave.color = waveColor;
    }

    private void PlayAccents(string[] accentIds, bool showParticles)
    {
        // 이중 완성에서 기존 배지는 함께 보여도 소리와 입자는 새로 켜진 조합에만 적용한다.
        foreach (var id in accentIds)
        {
            var accent = Array.Find(_accents, item => item?.Id == id);
            if (showParticles && accent?.Particles != null)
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

    private void Clear(bool stopAudio = true)
    {
        if (_links != null)
        {
            foreach (var line in _links)
            {
                if (line != null)
                {
                    line.enabled = false;
                }
            }
        }
        // 연출 도중 참조가 교체되어도 처음 입력을 막은 그룹을 해제한다.
        var overlay = _blockingOverlay != null ? _blockingOverlay : _overlay;
        _blockingOverlay = null;
        if (overlay != null)
        {
            overlay.blocksRaycasts = false;
            overlay.alpha = 0;
        }
        StopParticles();
        if (stopAudio && _audio != null)
        {
            _audio.Stop();
        }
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

    private void StopParticles()
    {
        foreach (var accent in _accents)
        {
            if (accent?.Particles != null)
            {
                accent.Particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }
    }
}
