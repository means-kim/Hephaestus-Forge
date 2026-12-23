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
    private float _volume;
    private float _speed;
    private float _auraAlpha;
    private float _fireAlpha;
    private float _emberAlpha;

    public event Action Finished;

    public void Play(RequestStatusManager requests, int bestLevel)
    {
        if (!isActiveAndEnabled || _input != null)
        {
            return;
        }
        _input = requests.LockInput();
        _age = 0;
        _volume = _music == null ? 0 : _music.volume;
        _speed = _lava == null ? 0 : _lava.speed;
        _auraAlpha = _aura.alpha;
        _fireAlpha = _fire.alpha;
        _emberAlpha = _ember.alpha;
        _title.text = "불꽃이 꺼졌다";
        _line.text = RecoveryText.Farewell(bestLevel);
        _blocker.SetActive(true);
        Draw();
    }

    private void Update()
    {
        if (_input == null)
        {
            return;
        }
        _age += Time.unscaledDeltaTime;
        if (_forgeMusic != null)
        {
            _forgeMusic.SetGain(1 - Mathf.InverseLerp(0, 0.3f, _age));
        }
        Draw();
        if (_age >= 3)
        {
            Restore();
            Finished?.Invoke();
        }
    }

    private void Draw()
    {
        if (_music != null)
        {
            _music.volume = _volume * (1 - Mathf.InverseLerp(0, 0.3f, _age));
        }
        _aura.alpha = _auraAlpha * (1 - Mathf.InverseLerp(0.3f, 0.8f, _age));
        if (_lava != null)
        {
            _lava.speed = _speed * (1 - Mathf.InverseLerp(0.8f, 1.3f, _age));
        }
        _fire.alpha = _fireAlpha * (1 - Mathf.InverseLerp(1.3f, 1.8f, _age));
        _ember.alpha = _emberAlpha * (1 - Mathf.InverseLerp(1.8f, 2.1f, _age));
        _black.alpha = Mathf.InverseLerp(2.1f, 2.5f, _age);
        _caption.alpha = Mathf.InverseLerp(2.5f, 3, _age);
    }

    private void OnDisable() => Restore();

    private void Restore()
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
        _aura.alpha = _auraAlpha;
        _fire.alpha = _fireAlpha;
        _ember.alpha = _emberAlpha;
        _black.alpha = _caption.alpha = 0;
        _blocker.SetActive(false);
    }
}
