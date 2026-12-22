using UnityEngine;

// 페이지와 문양은 기존 오브젝트를 재사용하고 중간에 닫아도 편집 시의 배치로 되돌린다.
public class CodexPageEffectsView : MonoBehaviour
{
    [SerializeField] private RectTransform _sheet;
    [SerializeField] private RectTransform[] _seals;
    [SerializeField] private ParticleSystem _dust;
    [SerializeField] private AudioSource _turnSound;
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
        if (direction == 0 || !isActiveAndEnabled)
        {
            return;
        }

        RestorePage();
        _baseScale = _sheet.localScale;
        _baseRotation = _sheet.localRotation;
        _sealScales ??= new Vector3[_seals.Length];
        for (int i = 0; i < _seals.Length; i++)
        {
            _sealScales[i] = _seals[i].localScale;
        }

        _elapsed = 0;
        _direction = direction > 0 ? 1 : -1;
        _activeSeal = category;
        Apply(0);
        if (_turnSound != null)
        {
            _turnSound.Stop();
            _turnSound.Play();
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
        if (_direction == 0)
        {
            return;
        }

        _elapsed += Time.unscaledDeltaTime;
        if (_elapsed >= _seconds)
        {
            RestorePage();
            return;
        }

        Apply(_elapsed / _seconds);
    }

    private void Apply(float progress)
    {
        float remaining = (1 - progress) * (1 - progress);
        _sheet.localRotation = _baseRotation * Quaternion.Euler(0, 55 * remaining * _direction, 0);
        _sheet.localScale = Vector3.Scale(_baseScale, new Vector3(1 - 0.15f * remaining, 1, 1));
        if (_activeSeal >= 0 && _activeSeal < _seals.Length)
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
        _sheet.localScale = _baseScale;
        _sheet.localRotation = _baseRotation;
        for (int i = 0; i < _seals.Length; i++)
        {
            _seals[i].localScale = _sealScales[i];
        }
    }

    private void OnEnable()
    {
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
        RestorePage();
        SetComplete(false);
        if (_turnSound != null)
        {
            _turnSound.Stop();
        }
    }
}
