using Cysharp.Threading.Tasks;
using UnityEngine;

// 새 외형에 처음 도달했을 때 장비를 부풀리며 빛을 터뜨린다.
public class EvolutionEffectView : MonoBehaviour
{
    // 장비 원문 §6.5의 입력 제한 시간과 같다.
    private const float Seconds = 0.5f;
    private const float PulseScale = 0.3f;

    [SerializeField] private GameFeelArtCatalog _gameFeelArt;
    [SerializeField] private Transform _equipment;
    private Sprite _originalFlash;
    private GameFeelArtCatalog.Entry _rankUp;
    [SerializeField] private SpriteRenderer _flash;

    private PlayEquipmentEffectUseCase _playEquipmentEffectUseCase;

    private const float Transition = 0.3f;
    private System.Guid? _owner;
    private int _arrival;
    private EquipmentEffectClock _clock;
    private float _duration;
    private Vector3 _rest;
    private int _playCount;

    public void Initialize(PlayEquipmentEffectUseCase playEquipmentEffectUseCase)
    {
        CancelPlayback();
        Unsubscribe();
        _playEquipmentEffectUseCase = playEquipmentEffectUseCase;
        _playEquipmentEffectUseCase.Requested += PlayAsync;
        _playEquipmentEffectUseCase.Growth += BeginGrowth;
    }

    private void BeginGrowth(System.Guid owner, float duration)
    {
        if (!isActiveAndEnabled || _playEquipmentEffectUseCase.ActiveLevel is not int arrival)
        {
            return;
        }

        CancelPlayback();
        if (_equipment == null)
        {
            return;
        }
        _owner = owner;
        _arrival = arrival;
        _duration = duration;
        _clock = default;
        _rest = _equipment.localScale;
        _rankUp = _gameFeelArt?.Find("SS10");
        _originalFlash = _flash != null ? _flash.sprite : null;
        Pose(0);
    }

    private void Update()
    {
        if (!_owner.HasValue)
        {
            return;
        }
        if (_equipment == null)
        {
            CancelPlayback();
            return;
        }

        _clock.Advance(Time.unscaledDeltaTime);
        // 긴 승급 잔광 도중 같은 검이 하락해도 이전 등급의 빛을 남기지 않는다.
        bool changed = _owner != _playEquipmentEffectUseCase.ActiveId || _playEquipmentEffectUseCase.ActiveLevel < _arrival;
        if (changed || _clock.Elapsed >= _duration)
        {
            CancelPlayback();
            return;
        }

        Pose(Mathf.Clamp01(_clock.Elapsed / Transition));
    }

    private void OnDisable()
    {
        _playCount++;
        CancelPlayback();
    }

    private void CancelPlayback()
    {
        if (_owner.HasValue)
        {
            _owner = null;
            if (_equipment != null)
            {
                _equipment.localScale = _rest;
            }
            if (_flash != null)
            {
                _flash.sprite = _originalFlash;
                _flash.color = Color.clear;
            }
        }
    }

    private void OnDestroy() => Unsubscribe();

    private void Unsubscribe()
    {
        if (_playEquipmentEffectUseCase != null)
        {
            _playEquipmentEffectUseCase.Requested -= PlayAsync;
            _playEquipmentEffectUseCase.Growth -= BeginGrowth;
        }
    }

    private async UniTask PlayAsync(EquipmentEffect effect)
    {
        if (effect != EquipmentEffect.Evolution)
        {
            return;
        }

        if (!isActiveAndEnabled)
        {
            return;
        }

        // 0.5초 입력 제한은 잔광과 별개다. 긴 잔광을 기다리지 않는다.
        int playId = ++_playCount;
        for (var clock = new EquipmentEffectClock(); clock.Elapsed < Seconds; clock.Advance(Time.unscaledDeltaTime))
        {
            await UniTask.Yield(destroyCancellationToken);
            if (playId != _playCount)
            {
                return;
            }
        }
    }

    private void Pose(float progress)
    {
        float pulse = Mathf.Sin(progress * Mathf.PI);
        _equipment.localScale = _rest * (1 - PulseScale * pulse * Mathf.Cos(progress * Mathf.PI));
        if (_flash != null)
        {
            _flash.sprite = _rankUp?.FrameAt(_clock.Elapsed) ?? _originalFlash;
            _flash.color = new Color(1, 1, 1, 1 - _clock.Elapsed / _duration);
        }
    }
}
