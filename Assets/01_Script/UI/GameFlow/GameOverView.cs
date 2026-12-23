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
    [SerializeField] private AudioSource _extinguish;

    private float _hudAlpha;
    private float _monoAlpha;
    private IDisposable _input;
    private float _age;
    private bool _paused;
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
        _age = 0;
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
    }

    private void OnApplicationPause(bool paused)
    {
        _paused = paused;
        _skipResumeFrame |= paused;
    }

    private void OnApplicationFocus(bool focused) => _skipResumeFrame |= !focused;

    private bool CanAdvance(bool focused)
    {
        // 탭 이탈 동안 Update가 멈춘 경우에도 첫 복귀 프레임의 경과량은 버린다.
        bool hidden = _paused || !focused;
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
        float before = _age;
        _age += Mathf.Min(Time.unscaledDeltaTime, 0.1f);
        if (before < 1.8f && _age >= 1.8f)
        {
            if (_ash != null)
            {
                _ash.Play();
            }
        }
        if (_forgeMusic != null)
        {
            _forgeMusic.SetGain(1 - Mathf.InverseLerp(0, 0.3f, _age));
        }
        Draw();
        if (_age >= Duration)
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
            _music.volume = _volume * (1 - Mathf.InverseLerp(0, 0.3f, _age));
        }
        SetAlpha(_hud, _hudAlpha * (1 - Mathf.InverseLerp(0, 0.5f, _age)));
        SetAlpha(_aura, _auraAlpha * (1 - Mathf.InverseLerp(1.2f, 1.8f, _age)));
        SetAlpha(_monochrome, Mathf.InverseLerp(1.8f, 2.3f, _age));
        if (_lava != null)
        {
            _lava.speed = _speed * LavaSpeed(_age);
        }
        SetAlpha(_fire, _fireAlpha * LavaSpeed(_age));
        SetAlpha(_ember, _emberAlpha * EmberPulse(_age));
        _black.alpha = Mathf.InverseLerp(2.3f, 2.7f, _age);
        _caption.alpha = CaptionAlpha(_age);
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
