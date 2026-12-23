using System;
using UnityEngine;

public class RunOpeningView : MonoBehaviour
{
    [SerializeField] private GameObject _blocker;
    [SerializeField] private CanvasGroup _dark;
    [SerializeField] private CanvasGroup _forge;
    [SerializeField] private RectTransform _sword;
    [SerializeField] private GameObject _line;
    [SerializeField] private CanvasGroup[] _panels;
    [SerializeField] private ParticleSystem _sparks;
    [SerializeField] private AudioSource _impact;

    private IDisposable _input;
    private Vector2 _rest;
    private bool _retry;
    private float _age;

    public event Action Finished;

    public void Play(RequestStatusManager requests, bool retry)
    {
        if (!isActiveAndEnabled || _input != null)
        {
            return;
        }
        _input = requests.LockInput();
        _retry = retry;
        _rest = _sword.anchoredPosition;
        _age = 0;
        _blocker.SetActive(true);
        Draw();
    }

    private void Update()
    {
        if (_input == null)
        {
            return;
        }
        float before = _age;
        _age += Time.unscaledDeltaTime;
        if (CrossedImpact(before) && !_retry)
        {
            _impact.Play();
            _sparks.Play();
        }
        Draw();
        if (_age >= Duration(_retry))
        {
            Restore();
            Finished?.Invoke();
        }
    }

    private bool CrossedImpact(float before) => before < 2 && _age >= 2;

    public static float Duration(bool retry) => retry ? 1 : 5;

    public static float Heat(bool retry, float age) =>
        retry ? Mathf.InverseLerp(0, 0.8f, age) : Mathf.InverseLerp(0.5f, 1.5f, age);

    private void Draw()
    {
        _forge.alpha = Heat(_retry, _age);
        _dark.alpha = 1 - _forge.alpha;
        float fall = _retry ? 1 : Mathf.InverseLerp(1.5f, 2, _age);
        float shake = Mathf.InverseLerp(2, 2.5f, _age);
        float offset = 900 * (1 - fall * fall) + Mathf.Sin(shake * 36) * (1 - shake) * 14;
        _sword.anchoredPosition = _rest + Vector2.up * offset;
        _line.SetActive(!_retry && _age is >= 2.5f and < 4);
        for (int i = 0; i < _panels.Length; i++)
        {
            float start = Duration(_retry) - 1 + 0.6f * i / _panels.Length;
            _panels[i].alpha = Mathf.InverseLerp(start, start + 0.4f, _age);
        }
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
        _sword.anchoredPosition = _rest;
        _forge.alpha = 1;
        _dark.alpha = 0;
        _line.SetActive(false);
        foreach (var panel in _panels)
        {
            panel.alpha = 1;
        }
        _blocker.SetActive(false);
    }
}
