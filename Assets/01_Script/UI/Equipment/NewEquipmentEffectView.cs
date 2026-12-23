using Cysharp.Threading.Tasks;
using UnityEngine;

// 신규 장비가 모루 위로 떨어져 튕기는 연출을 재생한다.
public class NewEquipmentEffectView : MonoBehaviour
{
    // 전체 시간 중 떨어지는 구간의 비율. 나머지는 착지 반동이다.
    private const float DropRatio = 0.6f;
    private const float DropHeight = 0.6f;
    private const float BounceScale = 0.15f;

    [SerializeField] private Transform _equipment;
    [SerializeField] private ParticleSystem _spark;
    [SerializeField] private AudioSource _landSound;

    private PlayEquipmentEffectUseCase _playEquipmentEffectUseCase;
    private int _playCount;
    private bool _playing;
    // 자세 복원이 끝나도 착지음과 불꽃은 남을 수 있다.
    private bool _hasLandingEffects;

    public void Initialize(PlayEquipmentEffectUseCase playEquipmentEffectUseCase)
    {
        CancelPlayback();
        Unsubscribe();
        _playEquipmentEffectUseCase = playEquipmentEffectUseCase;
        _playEquipmentEffectUseCase.Requested += PlayAsync;
    }

    private void OnDisable() => CancelPlayback();

    private void CancelPlayback()
    {
        if (!_playing && !_hasLandingEffects)
        {
            return;
        }

        bool restorePose = _playing;
        _playing = false;
        _hasLandingEffects = false;
        _playCount++;
        if (_landSound != null)
        {
            _landSound.Stop();
        }
        if (_spark != null)
        {
            _spark.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
        if (restorePose && _equipment != null)
        {
            Pose(1);
        }
    }

    private void OnDestroy() => Unsubscribe();

    private void Unsubscribe()
    {
        if (_playEquipmentEffectUseCase != null)
        {
            _playEquipmentEffectUseCase.Requested -= PlayAsync;
        }
    }

    private async UniTask PlayAsync(EquipmentEffect effect)
    {
        if (effect is not (EquipmentEffect.NewEquipment or EquipmentEffect.NewEquipmentAfterSale))
        {
            return;
        }

        if (!isActiveAndEnabled)
        {
            return;
        }

        CancelPlayback();
        if (_equipment == null)
        {
            return;
        }
        _playing = true;
        int playId = ++_playCount;
        var owner = _playEquipmentEffectUseCase.ActiveId;
        float seconds = _playEquipmentEffectUseCase.GetNewEquipmentSeconds(effect);
        bool isLanded = false;
        for (var clock = new EquipmentEffectClock(); clock.Elapsed < seconds; clock.Advance(Time.unscaledDeltaTime))
        {
            float progress = clock.Elapsed / seconds;
            if (!isLanded && progress >= DropRatio)
            {
                isLanded = true;
                Land();
            }

            Pose(progress);
            await UniTask.Yield(destroyCancellationToken);
            if (playId != _playCount)
            {
                return;
            }
            if (_equipment == null || owner != _playEquipmentEffectUseCase.ActiveId)
            {
                CancelPlayback();
                return;
            }
        }

        // 프레임이 길어 착지 구간을 건너뛰어도 불꽃과 소리는 낸다.
        if (!isLanded)
        {
            Land();
        }

        Pose(1);
        _playing = false;
    }

    private void Land()
    {
        _hasLandingEffects = _spark != null || _landSound != null;
        if (_spark != null)
        {
            _spark.Play();
        }
        if (_landSound != null)
        {
            _landSound.Play();
        }
    }

    private void Pose(float progress)
    {
        float drop = Mathf.Clamp01(progress / DropRatio);
        float bounce = Mathf.Clamp01((progress - DropRatio) / (1 - DropRatio));
        _equipment.localPosition = Vector3.up * (DropHeight * (1 - (drop * drop)));
        _equipment.localScale = new Vector3(1, 1 - (BounceScale * Mathf.Sin(bounce * Mathf.PI)), 1);
    }
}
