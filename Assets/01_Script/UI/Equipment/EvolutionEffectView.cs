using Cysharp.Threading.Tasks;
using UnityEngine;

// 새 외형에 처음 도달했을 때 장비를 부풀리며 빛을 터뜨린다.
public class EvolutionEffectView : MonoBehaviour
{
    // 장비 원문 §6.5의 입력 제한 시간과 같다.
    private const float Seconds = 0.5f;
    private const float PulseScale = 0.3f;

    [SerializeField] private Transform _equipment;
    [SerializeField] private SpriteRenderer _flash;

    private PlayEquipmentEffectUseCase _playEquipmentEffectUseCase;

    private bool _playing;
    private int _playCount;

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
        if (!_playing)
        {
            return;
        }

        _playing = false;
        _playCount++;
        if (_equipment != null)
        {
            _equipment.localScale = Vector3.one;
        }
        if (_flash != null)
        {
            _flash.color = new Color(1, 1, 1, 0);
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
        if (effect != EquipmentEffect.Evolution)
        {
            return;
        }

        if (!isActiveAndEnabled)
        {
            return;
        }

        CancelPlayback();
        _playing = true;
        int playId = ++_playCount;
        for (float elapsed = 0; elapsed < Seconds; elapsed += Time.unscaledDeltaTime)
        {
            Pose(elapsed / Seconds);
            await UniTask.Yield(destroyCancellationToken);
            if (playId != _playCount)
            {
                return;
            }
        }

        if (_equipment != null)
        {
            _equipment.localScale = Vector3.one;
        }
        if (_flash != null)
        {
            _flash.color = new Color(1, 1, 1, 0);
        }
        _playing = false;
    }

    private void Pose(float progress)
    {
        _equipment.localScale = Vector3.one * (1 + (PulseScale * Mathf.Sin(progress * Mathf.PI)));
        _flash.color = new Color(1, 1, 1, 1 - progress);
    }
}
