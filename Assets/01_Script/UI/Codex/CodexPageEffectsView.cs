using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// 페이지와 문양은 기존 오브젝트를 재사용하고 중간에 닫아도 편집 시의 배치로 되돌린다.
public class CodexPageEffectsView : MonoBehaviour
{
    [SerializeField] private RectTransform _sheet;
    [SerializeField] private RectTransform[] _seals;
    [SerializeField] private ParticleSystem _dust;
    [SerializeField] private AudioSource _turnSound;
    [SerializeField] private Image _bookOverlay;
    [SerializeField] private Sprite[] _bookFrames = System.Array.Empty<Sprite>();
    // 책 펼침 그림은 본문과 다른 객체에서 재생된다. 그동안 실루엣 해제를 미뤄 그림 아래에서 끝나지 않게 한다.
    internal CodexPageEffectsView Opening { get; set; }
    private bool OpeningBook => Opening != null && Opening._playing;
    private readonly List<(Image Icon, Vector3 Scale, Color Color)> _reveals = new(12);
    private float _revealTime;
    private float _bookTime;
    private bool _reverse;
    private bool _playing;
    private float _turnDuration;
    [SerializeField, Min(0.01f)] private float _seconds = 0.22f;
    private Vector3 _baseScale;
    private Quaternion _baseRotation;
    private Vector3[] _sealScales;
    private float _elapsed;
    private int _direction;
    private int _activeSeal;
    private bool _glowing;

    public void Turn(int direction, int category)
    {
        if (direction == 0 || !isActiveAndEnabled || _sheet == null)
        {
            return;
        }

        RestorePage();
        _baseScale = _sheet.localScale;
        _baseRotation = _sheet.localRotation;
        _sealScales ??= new Vector3[_seals.Length];
        for (int i = 0; i < _seals.Length; i++)
        {
            if (_seals[i] != null)
            {
                _sealScales[i] = _seals[i].localScale;
            }
        }

        _elapsed = 0;
        _turnDuration = _seconds;
        _direction = direction > 0 ? 1 : -1;
        _activeSeal = category;
        Apply(0);
        if (_turnSound != null)
        {
            _turnSound.Stop();
            _turnSound.Play();
        }
    }

    public void TurnTab(int direction, int category)
    {
        Turn(direction, category);
        _turnDuration = 0.12f;
    }

    // SS17은 승인된 4열 2행 시트를 좌상단부터 행 순서로 지정한다.
    public static int BookFrame(float seconds, bool reverse)
    {
        int frame = Mathf.Clamp(Mathf.FloorToInt(seconds * 16), 0, 7);
        return reverse ? 7 - frame : frame;
    }

    internal void BindBook(Image overlay, Sprite[] frames)
    {
        _bookOverlay = overlay;
        _bookFrames = frames;
    }

    public void PlayBook(bool reverse)
    {
        HideBook();
        if (!isActiveAndEnabled || _bookOverlay == null || _bookFrames.Length != 8)
        {
            return;
        }
        foreach (var frame in _bookFrames)
        {
            if (frame == null)
            {
                return;
            }
        }
        _playing = true;
        _reverse = reverse;
        _bookTime = 0;
        _bookOverlay.raycastTarget = false;
        _bookOverlay.sprite = _bookFrames[BookFrame(0, reverse)];
        _bookOverlay.enabled = true;
    }

    private void HideBook()
    {
        _playing = false;
        if (_bookOverlay != null)
        {
            _bookOverlay.enabled = false;
            _bookOverlay.sprite = null;
        }
    }

    public void Reveal(Image icon)
    {
        foreach (var item in _reveals)
        {
            if (item.Icon == icon)
            {
                return;
            }
        }
        _reveals.Add((icon, icon.transform.localScale, icon.color));
        icon.color = Color.black;
        _revealTime = 0;
    }

    public void ClearReveals()
    {
        foreach (var item in _reveals)
        {
            if (item.Icon != null)
            {
                item.Icon.transform.localScale = item.Scale;
                item.Icon.color = item.Color;
            }
        }
        _reveals.Clear();
    }

    private void UpdateBook()
    {
        if (_playing)
        {
            _bookTime += Time.unscaledDeltaTime;
            if (_bookTime >= 0.5f || _bookOverlay == null)
            {
                HideBook();
                return;
            }
            _bookOverlay.sprite = _bookFrames[BookFrame(_bookTime, _reverse)];
            return;
        }
        if (_reveals.Count == 0)
        {
            return;
        }
        _revealTime = OpeningBook ? 0 : _revealTime + Time.unscaledDeltaTime;
        float t = Mathf.Clamp01(_revealTime / _seconds);
        foreach (var item in _reveals)
        {
            if (item.Icon == null)
            {
                continue;
            }
            float pulse = Mathf.Sin(Mathf.PI * t);
            item.Icon.color = Color.Lerp(Color.Lerp(Color.black, item.Color, 2 * t), new Color(1, 0.8f, 0.35f), pulse);
            item.Icon.transform.localScale = item.Scale * (1 + 0.12f * pulse);
        }
        if (t >= 1)
        {
            ClearReveals();
        }
    }

    public void SetComplete(bool complete)
    {
        if (_dust == null || _glowing == complete)
        {
            return;
        }

        _glowing = complete;
        if (complete)
        {
            var main = _dust.main;
            main.useUnscaledTime = true;
            _dust.Play(true);
        }
        else
        {
            _dust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
    }

    private void Update()
    {
        UpdateBook();
        if (_direction == 0)
        {
            return;
        }

        _elapsed += Time.unscaledDeltaTime;
        if (_elapsed >= _turnDuration)
        {
            RestorePage();
            return;
        }

        Apply(_elapsed / _turnDuration);
    }

    private void Apply(float progress)
    {
        if (_sheet == null)
        {
            RestorePage();
            return;
        }
        float remaining = (1 - progress) * (1 - progress);
        _sheet.localRotation = _baseRotation * Quaternion.Euler(0, 55 * remaining * _direction, 0);
        _sheet.localScale = Vector3.Scale(_baseScale, new Vector3(1 - 0.15f * remaining, 1, 1));
        if (_activeSeal >= 0 && _activeSeal < _seals.Length && _seals[_activeSeal] != null)
        {
            _seals[_activeSeal].localScale = _sealScales[_activeSeal] * (1 + 0.12f * Mathf.Sin(progress * Mathf.PI));
        }
    }

    private void RestorePage()
    {
        if (_direction == 0)
        {
            return;
        }

        _direction = 0;
        if (_sheet != null)
        {
            _sheet.localScale = _baseScale;
            _sheet.localRotation = _baseRotation;
        }
        for (int i = 0; i < _seals.Length; i++)
        {
            if (_seals[i] != null)
            {
                _seals[i].localScale = _sealScales[i];
            }
        }
    }

    private void OnEnable()
    {
        HideBook();
        if (_dust != null)
        {
            _dust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
    }

    private void OnDisable()
    {
        Stop();
    }

    public void Stop()
    {
        HideBook();
        ClearReveals();
        RestorePage();
        SetComplete(false);
        if (_turnSound != null)
        {
            _turnSound.Stop();
        }
    }
}
