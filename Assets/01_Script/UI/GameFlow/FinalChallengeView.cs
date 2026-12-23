using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class FinalChallengeView : MonoBehaviour
{
    [SerializeField] private HoldButtonView _hold;
    [SerializeField] private Image _holdFill;
    [SerializeField] private CanvasGroup _gauge;
    [SerializeField] private RectTransform _frame;
    [SerializeField] private CanvasGroup _surroundings;
    [SerializeField] private GameObject _effects;
    [SerializeField] private GameObject _entryBlocker;
    [SerializeField] private CanvasGroup _caption;
    [SerializeField] private TMP_Text _heading;
    [SerializeField] private TMP_Text _line;
    [SerializeField] private CanvasGroup _column;
    [SerializeField] private CanvasGroup _energy;
    [SerializeField] private RectTransform _rune;
    [SerializeField] private ParticleSystem _flames;
    [SerializeField] private ParticleSystem _release;
    [SerializeField] private AudioSource _music;
    [SerializeField] private AudioSource _heartbeat;
    [SerializeField] private Image _challengeButton;
    [SerializeField] private AudioSource _chargeSound;
    [SerializeField] private AudioSource _cancelSound;

    private readonly FinalChallengeSequence _sequence = new();
    private Vector2 _origin;
    private Vector3 _scale;
    private Quaternion _rotation;
    private float _alpha;
    private float _volume;
    private bool _beat;
    private bool _paused;
    private bool _focused = true;
    private bool _suspended;

    // 상점·일시정지 감쇠. 음악의 기준 음량은 바꾸지 않고 그릴 때만 곱한다.
    public Func<float> MusicDuck { get; set; }

    public event Action EntryFinished;
    public event Action Enabled;
    public bool IsActive => _sequence.Active;

    private void OnEnable() => Enabled?.Invoke();

    // 활성 장비가 최종 도전 화면에 실제로 진입했을 때만 호출한다.
    public void Enter(bool alreadySeen, bool resume = false)
    {
        // 방어 복귀 직후 새 입력이 들어오면 첫 LateUpdate에서는 이미 게이지가 차 있다.
        if (!isActiveAndEnabled || !_sequence.Enter(alreadySeen, resume, _holdFill.fillAmount <= 0))
        {
            return;
        }
        _origin = _frame.anchoredPosition;
        _scale = _frame.localScale;
        _rotation = _rune.localRotation;
        _alpha = _surroundings.alpha;
        _volume = _music == null ? 0 : _music.volume;
        _heading.text = "운명의 망치질";
        _line.text = "이제 자네의 망치가 어디까지 닿을지 나조차 궁금하군.";
        _hold.SetEntering(_sequence.Entering);
        _hold.Completed += CompleteHold;
        ShowEffects();
        if (_music != null)
        {
            _music.Play();
        }
        RefreshVisibility();
    }

    private void ShowEffects()
    {
        _effects.SetActive(true);
        Draw();
        // 탭 이탈 때 풀을 비운 뒤에도 대기 불꽃만 다시 켠다. 취소 입자는 재생하지 않는다.
        if (_flames != null)
        {
            _flames.Play();
        }
    }

    private void LateUpdate()
    {
        if (!_sequence.Active || _suspended)
        {
            return;
        }
        bool finished = _sequence.AdvanceEntry(Mathf.Min(Time.unscaledDeltaTime, 0.1f));
        // 앞서 실행된 홀드 버튼이 그린 값만 읽는다. 완료 이벤트는 게이지 초기화와 같은 프레임에 온다.
        float previous = _sequence.ChargeSeconds;
        _sequence.ObserveGauge(_holdFill.fillAmount);
        if (previous == 0 && _sequence.ChargeSeconds > 0)
        {
            StopRelease();
            if (_chargeSound != null)
            {
                _chargeSound.Play();
            }
        }
        if (previous > 0 && _sequence.ChargeSeconds == 0)
        {
            ReleaseEnergy();
        }
        Draw();
        if (finished)
        {
            _hold.SetEntering(false);
            EntryFinished?.Invoke();
        }
    }

    private void Draw()
    {
        float t = _sequence.Age / _sequence.Duration;
        float shake = Mathf.InverseLerp(0.06f, 0.25f, t);
        _frame.anchoredPosition = _origin + Vector2.up * (Mathf.Sin(shake * 32) * (1 - shake) * 12);
        if (_challengeButton != null)
        {
            _challengeButton.enabled = _challengeButton.sprite != null;
        }
        _entryBlocker.SetActive(_sequence.Entering);
        _caption.alpha = Mathf.InverseLerp(0.1f, 0.25f, t) * (1 - Mathf.InverseLerp(0.8f, 1, t));
        _column.alpha = _sequence.Entering ? Mathf.Sin(t * Mathf.PI) : 0;
        _frame.localScale = _scale * (1 + 0.12f * _sequence.Zoom);
        _surroundings.alpha = _alpha * _sequence.Surroundings;
        _gauge.alpha = _sequence.Gauge;
        _energy.alpha = _sequence.Energy;
        _rune.localRotation = _rotation * Quaternion.Euler(0, 0, 360 * _sequence.Rotation);
        if (_music != null)
        {
            _music.volume = _sequence.Silent ? 0 : _volume * (MusicDuck?.Invoke() ?? 1);
        }
        if (_sequence.Silent)
        {
            StopCharge();
        }
        if (_beat == _sequence.Heartbeat)
        {
            return;
        }
        _beat = _sequence.Heartbeat;
        if (_heartbeat == null)
        {
            return;
        }
        if (_beat)
        {
            _heartbeat.Play();
        }
        else
        {
            _heartbeat.Stop();
        }
    }

    public void CancelHold()
    {
        if (!_sequence.Active || _suspended)
        {
            return;
        }
        if (_sequence.ChargeSeconds > 0)
        {
            ReleaseEnergy();
        }
        _sequence.Interrupt(gaugeCleared: _holdFill.fillAmount <= 0);
        Draw();
    }

    private void ReleaseEnergy()
    {
        StopCharge();
        if (_release != null)
        {
            _release.Play();
        }
        if (_cancelSound != null)
        {
            _cancelSound.Play();
        }
    }

    private void StopCharge()
    {
        if (_chargeSound != null)
        {
            _chargeSound.Stop();
        }
    }

    private void StopRelease()
    {
        if (_cancelSound != null)
        {
            _cancelSound.Stop();
        }
        if (_release != null)
        {
            _release.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
    }

    private void CompleteHold()
    {
        // 먼저 호출된 완료 구독자가 이미 화면을 닫았을 수 있다.
        if (_sequence.Active && !_suspended)
        {
            StopCharge();
            _sequence.Interrupt(gaugeCleared: _holdFill.fillAmount <= 0);
            Draw();
        }
    }

    private void OnApplicationFocus(bool focused)
    {
        _focused = focused;
        RefreshVisibility();
    }

    private void OnApplicationPause(bool paused)
    {
        _paused = paused;
        RefreshVisibility();
    }

    private void RefreshVisibility()
    {
        bool hidden = _paused || !_focused;
        if (!_sequence.Active || hidden == _suspended)
        {
            return;
        }
        _suspended = hidden;
        if (hidden)
        {
            Restore();
            if (_music != null)
            {
                _music.Pause();
            }
            return;
        }
        _sequence.Interrupt(gaugeCleared: _holdFill.fillAmount <= 0);
        ShowEffects();
        if (_music != null)
        {
            _music.UnPause();
        }
    }

    private void OnDisable() => Leave();

    public void Leave()
    {
        if (!_sequence.Active)
        {
            return;
        }
        if (_hold != null)
        {
            _hold.Completed -= CompleteHold;
            _hold.CancelHold();
        }
        _sequence.Leave();
        Restore();
        _suspended = false;
        if (_music != null)
        {
            _music.Stop();
        }
    }

    private void Restore()
    {
        _sequence.Interrupt();
        StopCharge();
        StopRelease();
        if (_challengeButton != null)
        {
            _challengeButton.enabled = false;
        }
        if (_frame != null)
        {
            _frame.anchoredPosition = _origin;
            _frame.localScale = _scale;
        }
        if (_rune != null)
        {
            _rune.localRotation = _rotation;
        }
        if (_surroundings != null)
        {
            _surroundings.alpha = _alpha;
        }
        if (_gauge != null)
        {
            _gauge.alpha = 0;
        }
        if (_energy != null)
        {
            _energy.alpha = 0;
        }
        if (_caption != null)
        {
            _caption.alpha = 0;
        }
        if (_column != null)
        {
            _column.alpha = 0;
        }
        if (_entryBlocker != null)
        {
            _entryBlocker.SetActive(false);
        }
        if (_effects != null)
        {
            _effects.SetActive(false);
        }
        _beat = false;
        if (_heartbeat != null)
        {
            _heartbeat.Stop();
        }
        if (_flames != null)
        {
            _flames.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
        if (_music != null)
        {
            _music.volume = _volume;
        }
    }
}
