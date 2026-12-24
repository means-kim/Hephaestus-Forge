using System;
using System.Linq;
using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class CodexPresentationView : MonoBehaviour
{
    [SerializeField] private GameFeelArtCatalog _gameFeelArt;
    [SerializeField] private CanvasGroup _panel;
    [SerializeField] private GameObject _shade;
    [SerializeField] private TMP_Text _title;
    [SerializeField] private TMP_Text _reward;
    [SerializeField] private TMP_Text[] _badges;
    [SerializeField] private Image[] _icons;
    [SerializeField] private GameObject[] _seals;
    [SerializeField] private GameObject _goldCover;
    [SerializeField] private Image _entryGlow;
    [SerializeField] private Image _gauge;
    [SerializeField] private Image _wax;
    [SerializeField] private Sprite[] _waxFrames = Array.Empty<Sprite>();
    [SerializeField] private GameObject _stamp;
    [SerializeField] private GameObject _laurel;
    [SerializeField] private GameObject _emblem;
    [SerializeField] private Animator _book;
    [SerializeField] private ParticleSystem _sparks;
    [SerializeField] private AudioSource _audio;
    [SerializeField] private AudioClip _registration;
    [SerializeField] private AudioClip _category;
    [SerializeField] private AudioClip _complete;
    // 프리팹에 놓인 여섯 칸의 간격이다.
    private const float SlotSpacing = 144;
    private static readonly Vector2 MarkSize = new Vector2(96, 96);
    private int _sequence;
    private Color _glowColor;
    private CodexPresentation _current;
    private bool _paused;
    private bool _focused = true;
    private bool Hidden => _paused || !_focused;

    public Func<string, Sprite> ResolveIcon { get; set; }
    internal Func<string, string> ResolveBadgeName { get; set; }

    private void Awake()
    {
        BindArt();
        if (_entryGlow != null)
        {
            _glowColor = _entryGlow.color;
            // 창 배경 위, 등록 그림과 이름 아래에 그려 빛 테두리가 내용을 가리지 않게 한다.
            _entryGlow.transform.SetAsFirstSibling();
        }
        _book.updateMode = AnimatorUpdateMode.UnscaledTime;
        var main = _sparks.main;
        main.useUnscaledTime = true;
        Hide();
    }

    private void BindArt()
    {
        if (_gameFeelArt == null)
        {
            return;
        }
        CodexArt.Apply(_goldCover, _gameFeelArt.Find("UI30")?.FrameAt(0));
        var frames = CodexArt.Frames(_gameFeelArt, "SS20", 6);
        if (frames != null)
        {
            _waxFrames = frames;
            if (_wax == null)
            {
                _wax = CodexArt.Layer(_book.transform, "SS20", new Vector2(96, 96), new Vector2(0, -80));
            }
        }
        _stamp = BindMark(_stamp, "UI29", new Vector2(0, -80), MarkSize);
        // 위가 열린 월계관으로 왼쪽 위의 황금 표지를 아래에서 감싼다.
        _laurel = BindMark(_laurel, "UI27", new Vector2(-394, 195), new Vector2(128, 64));
        _emblem = BindMark(_emblem, "UI31", new Vector2(394, 213), MarkSize);
    }

    private GameObject BindMark(GameObject target, string id, Vector2 position, Vector2 size)
    {
        var sprite = _gameFeelArt.Find(id)?.FrameAt(0);
        if (sprite != null)
        {
            if (target == null)
            {
                target = CodexArt.Layer(_book.transform, id, size, position).gameObject;
            }
            CodexArt.Apply(target, sprite);
        }
        return target;
    }

    // 프리팹에 게이지가 없을 때만 등록 그림과 보상 글 사이에 만든다.
    internal void BindGauge(Sprite sprite)
    {
        if (_gauge != null || sprite == null)
        {
            return;
        }
        _gauge = CodexArt.Layer(_book.transform, "UI20", new Vector2(352, 24), new Vector2(0, -61));
        _gauge.transform.SetAsFirstSibling();
        _gauge.sprite = sprite;
        _gauge.type = Image.Type.Filled;
        _gauge.fillMethod = Image.FillMethod.Horizontal;
        _gauge.fillAmount = 0;
        _gauge.enabled = false;
    }

    public async UniTask ShowAsync(CodexPresentation item)
    {
        if (!isActiveAndEnabled)
        {
            return;
        }

        int sequence = ++_sequence;
        try
        {
            // 앞선 일반 등록이 끝나기 전에 완성 연출이 들어와도 같은 슬롯과 음원을 재사용한다.
            Hide();
            _panel.alpha = 1;
            _panel.blocksRaycasts = item.Blocking;
            if (_entryGlow != null)
            {
                _entryGlow.raycastTarget = false;
                _entryGlow.enabled = !item.Blocking;
            }
            _shade.SetActive(item.Blocking);
            if (_goldCover != null)
            {
                _goldCover.SetActive(item.Complete);
            }
            string[] keys = { "equipment", "relic", "synergy", "buff" };
            for (int i = 0; i < Math.Min(keys.Length, _seals.Length); i++)
            {
                if (_seals[i] != null)
                {
                    _seals[i].SetActive(item.Complete || item.Categories.Contains(keys[i]));
                }
            }

            _title.text = item.Complete ? "신화의 서 완성" : item.Blocking ? "카테고리 완성" : "도감 등록";
            if (item.RegisteredIds.Length > 1)
            {
                _title.text += $" · {item.RegisteredIds.Length}종";
            }
            var g = item.Growth;
            string completion = item.CompletionText.Length > 0 ? $"{item.CompletionText}\n" : "";
            _reward.text = $"{completion}누적 보상 · 시작 골드 +{g.GoldBonus} · 에테르 +{g.EtherBonus} · 무료 갱신 {g.FreeRefreshMax}회\n"
                + $"희귀 +{g.RareBonus * 100:0.##}%p · 전설 +{g.LegendaryBonus * 100:0.##}%p · 버프 +{g.BuffBonus * 100:0.##}%";
            _book.enabled = true;
            _book.Play(item.Complete ? "Complete" : item.Blocking ? "Category" : "Registration", 0, 0);
            _sparks.Play();
            _audio.clip = item.Complete ? _complete : item.Blocking ? _category : _registration;
            _audio.Play();
            int count = Math.Min(Math.Min(_badges.Length, _icons.Length), item.RegisteredIds.Length);
            CenterSlots(count);
            int visible = 0;
            _current = item;
            if (Hidden)
            {
                PauseEffects();
            }
            while (sequence == _sequence && _panel != null)
            {
                float fraction = item.FractionAt(Time.unscaledTimeAsDouble, !Hidden);
                if (fraction >= 1)
                {
                    break;
                }

                while (visible < count && visible <= fraction * count * 2)
                {
                    string id = item.RegisteredIds[visible];
                    if (_badges[visible] == null || _icons[visible] == null)
                    {
                        visible++;
                        continue;
                    }
                    _badges[visible].text = ResolveBadgeName?.Invoke(id);
                    _badges[visible].gameObject.SetActive(true);
                    _icons[visible].sprite = ResolveIcon?.Invoke(id);
                    _icons[visible].enabled = _icons[visible].sprite != null;
                    visible++;
                }

                _panel.alpha = Mathf.Clamp01((1 - fraction) * 6);
                if (item.Blocking)
                {
                    DrawCompletion(item, fraction * item.Seconds);
                }
                if (_entryGlow != null && _entryGlow.enabled)
                {
                    var color = _entryGlow.color;
                    color.a = Mathf.Sin(fraction * Mathf.PI);
                    _entryGlow.color = color;
                }
                await UniTask.Yield(PlayerLoopTiming.Update, destroyCancellationToken);
            }
        }
        finally
        {
            if (this != null && sequence == _sequence)
            {
                Hide();
            }
        }
    }

    // 여섯 칸보다 적게 등록돼도 그림과 이름이 창 가운데에 모이게 한다.
    private void CenterSlots(int count)
    {
        for (int i = 0; i < count; i++)
        {
            float x = (i - ((count - 1) / 2f)) * SlotSpacing;
            SetSlotX(_icons[i], x);
            SetSlotX(_badges[i], x);
        }
    }

    private static void SetSlotX(Graphic graphic, float x)
    {
        if (graphic != null)
        {
            var rect = graphic.rectTransform;
            rect.anchoredPosition = new Vector2(x, rect.anchoredPosition.y);
        }
    }

    private void DrawCompletion(CodexPresentation item, float seconds)
    {
        // 여러 분류가 함께 완성돼도 같은 게이지와 밀랍 한 세트를 재사용한다.
        bool category = item.Categories.Length > 0;
        if (_gauge != null)
        {
            _gauge.enabled = category;
            _gauge.fillAmount = Mathf.Clamp01(seconds);
        }
        int frame = Mathf.FloorToInt((seconds - 1) * 16);
        if (_wax != null && _waxFrames.Length == 6)
        {
            bool show = category && frame >= 0 && frame < 6;
            _wax.sprite = show ? _waxFrames[frame] : null;
            _wax.enabled = _wax.sprite != null;
        }
        if (_stamp != null)
        {
            _stamp.SetActive(category && frame >= 6);
        }
        if (_laurel != null)
        {
            _laurel.SetActive(item.Complete && seconds >= 2);
        }
        if (_emblem != null)
        {
            _emblem.SetActive(item.Complete && seconds >= 3);
        }
    }

    private void OnApplicationFocus(bool focused)
    {
        bool hidden = Hidden;
        _focused = focused;
        if (hidden != Hidden)
        {
            PauseEffects();
        }
    }

    private void OnApplicationPause(bool paused)
    {
        bool hidden = Hidden;
        _paused = paused;
        if (hidden != Hidden)
        {
            PauseEffects();
        }
    }

    private void PauseEffects()
    {
        if (_current == null)
        {
            return;
        }
        _current.FractionAt(Time.unscaledTimeAsDouble, !Hidden);
        _book.speed = Hidden ? 0 : 1;
        if (Hidden)
        {
            _audio.Pause();
            if (_sparks.isPlaying)
            {
                _sparks.Pause();
            }
        }
        else
        {
            _audio.UnPause();
            if (_sparks.isPaused)
            {
                _sparks.Play();
            }
        }
    }

    private void Hide()
    {
        _current = null;
        if (_panel != null)
        {
            _panel.alpha = 0;
            _panel.blocksRaycasts = false;
        }
        if (_entryGlow != null)
        {
            _entryGlow.enabled = false;
            _entryGlow.color = _glowColor;
        }
        if (_sparks != null)
        {
            _sparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
        if (_audio != null)
        {
            _audio.Stop();
            _audio.clip = null;
        }
        if (_book != null)
        {
            _book.speed = 1;
            _book.enabled = false;
        }
        if (_shade != null)
        {
            _shade.SetActive(false);
        }
        if (_goldCover != null)
        {
            _goldCover.SetActive(false);
        }
        if (_gauge != null)
        {
            _gauge.enabled = false;
            _gauge.fillAmount = 0;
        }
        if (_wax != null)
        {
            _wax.enabled = false;
            _wax.sprite = null;
        }
        if (_stamp != null)
        {
            _stamp.SetActive(false);
        }
        if (_laurel != null)
        {
            _laurel.SetActive(false);
        }
        if (_emblem != null)
        {
            _emblem.SetActive(false);
        }
        foreach (var seal in _seals)
        {
            if (seal != null)
            {
                seal.SetActive(false);
            }
        }

        foreach (var badge in _badges)
        {
            if (badge != null)
            {
                badge.gameObject.SetActive(false);
            }
        }

        foreach (var icon in _icons)
        {
            if (icon != null)
            {
                icon.enabled = false;
                icon.sprite = null;
            }
        }
    }

    private void OnDisable() => Stop();

    internal void Stop()
    {
        ++_sequence;
        Hide();
    }
}
