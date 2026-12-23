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
        _volume = _music == null ? 0 : _music.volume;
        _speed = _lava == null ? 0 : _lava.speed;
        _auraAlpha = _aura == null ? 0 : _aura.alpha;
        _fireAlpha = _fire == null ? 0 : _fire.alpha;
        _emberAlpha = _ember == null ? 0 : _ember.alpha;
        _title.text = "불꽃이 꺼졌다";
        _line.text = RecoveryText.Farewell(bestLevel);
        _blocker.SetActive(true);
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
        _age += Time.unscaledDeltaTime;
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

    public static float LavaSpeed(float age) => 1 - Mathf.InverseLerp(0.8f, 1.3f, age);
    public static float CaptionAlpha(float age) => Mathf.InverseLerp(2.5f, Duration, age);

    private void Draw()
    {
        if (_music != null)
        {
            _music.volume = _volume * (1 - Mathf.InverseLerp(0, 0.3f, _age));
        }
        SetAlpha(_aura, _auraAlpha * (1 - Mathf.InverseLerp(0.3f, 0.8f, _age)));
        if (_lava != null)
        {
            _lava.speed = _speed * LavaSpeed(_age);
        }
        SetAlpha(_fire, _fireAlpha * (1 - Mathf.InverseLerp(1.3f, 1.8f, _age)));
        SetAlpha(_ember, _emberAlpha * (1 - Mathf.InverseLerp(1.8f, 2.1f, _age)));
        _black.alpha = Mathf.InverseLerp(2.1f, 2.5f, _age);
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
        SetAlpha(_aura, _auraAlpha);
        SetAlpha(_fire, _fireAlpha);
        SetAlpha(_ember, _emberAlpha);
        _black.alpha = _caption.alpha = 0;
        _blocker.SetActive(false);
        Finished?.Invoke();
    }
}
