using System;
using TMPro;
using UnityEngine;

public class GameOverView : MonoBehaviour
{
    [SerializeField] private GameObject _blocker;
    [SerializeField] private AudioSource _music;
    [SerializeField] private ForgeMusicView _forgeMusic;
    [SerializeField] private CanvasGroup _aura;
    [SerializeField] private Animator _lava;
    [SerializeField] private CanvasGroup _fire;
    [SerializeField] private CanvasGroup _ember;
    [SerializeField] private CanvasGroup _black;
    [SerializeField] private CanvasGroup _caption;
    [SerializeField] private TMP_Text _title;
    [SerializeField] private TMP_Text _line;

    [SerializeField] private CanvasGroup _hud;
    [SerializeField] private CanvasGroup _monochrome;
    [SerializeField] private ParticleSystem _ash;
    [SerializeField] private GameFeelArtCatalog _gameFeelArt;
    private readonly ForgeDecoration _fallingAsh = new(18);
    private Sprite _ashSprite;
    [SerializeField] private AudioSource _extinguish;

    private float _hudAlpha;
    private float _monoAlpha;
    private IDisposable _input;
    private double _elapsed;
    private float Age => (float)_elapsed;
    private bool _paused;
    private bool _focused = true;
    private bool _effectsPaused;
    private bool _resumeAsh;
    private bool _skipResumeFrame;
    private float _volume;
    private float _speed;
    private float _auraAlpha;
    private float _fireAlpha;
    private float _emberAlpha;

    public event Action Finished;

    public void Play(RequestStatusManager requests, int bestLevel)
    {
        // Binder는 재생을 요청한 뒤 Finished를 기다린다. 중복 요청은 진행 중인 재생에 합류한다.
        if (_input != null)
        {
            return;
        }
        if (!isActiveAndEnabled)
        {
            Finished?.Invoke();
            return;
        }
        _input = requests.LockInput();
        _elapsed = 0;
        _ashSprite = _gameFeelArt?.Find("FX30")?.FrameAt(0);
        _hudAlpha = _hud == null ? 0 : _hud.alpha;
        _monoAlpha = _monochrome == null ? 0 : _monochrome.alpha;
        _volume = _music == null ? 0 : _music.volume;
        _speed = _lava == null ? 0 : _lava.speed;
        _auraAlpha = _aura == null ? 0 : _aura.alpha;
        _fireAlpha = _fire == null ? 0 : _fire.alpha;
        _emberAlpha = _ember == null ? 0 : _ember.alpha;
        _title.text = "불꽃이 꺼졌다";
        _line.text = RecoveryText.Farewell(bestLevel);
        _blocker.SetActive(true);
        if (_extinguish != null)
        {
            _extinguish.Play();
        }
        Draw();
        SyncEffects(_paused || !_focused || !Application.isFocused);
    }

    private void OnApplicationPause(bool paused)
    {
        _paused = paused;
        SyncEffects(_paused || !_focused);
    }

    private void OnApplicationFocus(bool focused)
    {
        _focused = focused;
        SyncEffects(_paused || !_focused);
    }

    private void SyncEffects(bool hidden)
    {
        _skipResumeFrame |= hidden;
        if (_input == null || _effectsPaused == hidden)
        {
            return;
        }
        // 채널 음소거만으로는 SE31의 재생 시간이 계속 흐른다.
        _effectsPaused = hidden;
        EndingBirthView.SetPaused(_extinguish, hidden);
        if (_lava != null)
        {
            _lava.speed = hidden ? 0 : _speed * LavaSpeed(Age);
        }
        if (hidden && _ashSprite == null && _ash != null && _ash.isPlaying)
        {
            _ash.Pause();
            _resumeAsh = true;
        }
        else if (!hidden && _resumeAsh)
        {
            _resumeAsh = false;
            if (_ash != null && _ash.isPaused)
            {
                _ash.Play();
            }
        }
    }

    private bool CanAdvance(bool focused)
    {
        // 탭 이탈 동안 Update가 멈춘 경우에도 첫 복귀 프레임의 경과량은 버린다.
        bool hidden = _paused || !_focused || !focused;
        SyncEffects(hidden);
        bool advance = !hidden && !_skipResumeFrame;
        _skipResumeFrame = hidden;
        return advance;
    }

    private void Update()
    {
        if (_input == null || !CanAdvance(Application.isFocused))
        {
            return;
        }
        Advance(Time.unscaledDeltaTime);
    }

    private void Advance(float delta)
    {
        // 60fps의 180번째 프레임에서 반올림 오차로 입력 잠금이 한 프레임 더 남지 않게 한다.
        float before = Age;
        _elapsed += Mathf.Min(delta, 0.1f);
        if (before < 1.8f && Age >= 1.8f)
        {
            if (_ashSprite == null && _ash != null)
            {
                _ash.Play();
            }
        }
        if (_forgeMusic != null)
        {
            _forgeMusic.SetGain(1 - Mathf.InverseLerp(0, 0.3f, Age));
        }
        Draw();
        if (Age >= Duration)
        {
            Finish();
        }
    }

    public const float Duration = 3;

    public static float LavaSpeed(float age) => 1 - Mathf.InverseLerp(0.5f, 1.2f, age);
    public static float CaptionAlpha(float age) => Mathf.InverseLerp(2.7f, Duration, age);

    public static float EmberPulse(float age)
    {
        float t = Mathf.InverseLerp(1.8f, 2.3f, age);
        return age < 1.8f ? 1 : 0.5f * (1 - Mathf.Cos(t * 4 * Mathf.PI));
    }

    private void Draw()
    {
        if (_music != null)
        {
            _music.volume = _volume * (1 - Mathf.InverseLerp(0, 0.3f, Age));
        }
        SetAlpha(_hud, _hudAlpha * (1 - Mathf.InverseLerp(0, 0.5f, Age)));
        SetAlpha(_aura, _auraAlpha * (1 - Mathf.InverseLerp(1.2f, 1.8f, Age)));
        SetAlpha(_monochrome, Mathf.InverseLerp(1.8f, 2.3f, Age));
        if (_lava != null)
        {
            _lava.speed = _speed * LavaSpeed(Age);
        }
        SetAlpha(_fire, _fireAlpha * LavaSpeed(Age));
        SetAlpha(_ember, _emberAlpha * EmberPulse(Age));
        // 기존 암전과 자막 뒤에 놓고, 숨김·복귀 시에도 게임오버 시계만 따른다.
        _fallingAsh.DrawAsh(_blocker.transform, _ashSprite, Age - 1.8f);
        _black.alpha = Mathf.InverseLerp(2.3f, 2.7f, Age);
        _caption.alpha = CaptionAlpha(Age);
    }

    private static void SetAlpha(CanvasGroup group, float alpha)
    {
        if (group != null)
        {
            group.alpha = alpha;
        }
    }

    private void OnDisable() => Finish();

    private void Finish()
    {
        if (_input == null)
        {
            return;
        }
        _input.Dispose();
        _input = null;
        _skipResumeFrame = false;
        _effectsPaused = false;
        _resumeAsh = false;
        _fallingAsh.Hide();
        _ashSprite = null;
        if (_forgeMusic != null)
        {
            _forgeMusic.Stop();
        }
        if (_music != null)
        {
            _music.volume = _volume;
        }
        if (_lava != null)
        {
            _lava.speed = _speed;
        }
        if (_ash != null)
        {
            _ash.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
        if (_extinguish != null)
        {
            _extinguish.Stop();
        }
        SetAlpha(_hud, _hudAlpha);
        SetAlpha(_monochrome, _monoAlpha);
        SetAlpha(_aura, _auraAlpha);
        SetAlpha(_fire, _fireAlpha);
        SetAlpha(_ember, _emberAlpha);
        SetAlpha(_black, 0);
        SetAlpha(_caption, 0);
        if (_blocker != null)
        {
            _blocker.SetActive(false);
        }
        Finished?.Invoke();
    }
}
