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

    public void Initialize(PlayEquipmentEffectUseCase playEquipmentEffectUseCase)
    {
        _playEquipmentEffectUseCase = playEquipmentEffectUseCase;
        _playEquipmentEffectUseCase.Requested += PlayAsync;
    }

    private void OnDestroy()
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

        for (float elapsed = 0; elapsed < Seconds; elapsed += Time.unscaledDeltaTime)
        {
            Pose(elapsed / Seconds);
            await UniTask.Yield(destroyCancellationToken);
        }

        Pose(1);
    }

    private void Pose(float progress)
    {
        _equipment.localScale = Vector3.one * (1 + (PulseScale * Mathf.Sin(progress * Mathf.PI)));
        _flash.color = new Color(1, 1, 1, 1 - progress);
    }
}
