using System;

// 강화 연출에서 환경음이 반응할 타격과 담금질 순간을 골라 알린다.
public class WatchForgeCueUseCase
{
    private readonly EquipmentManager _equipmentManager;
    private string _revealedId;

    public WatchForgeCueUseCase(PlayEnhanceEffectUseCase playEnhanceEffectUseCase, EquipmentManager equipmentManager)
    {
        _equipmentManager = equipmentManager;
        playEnhanceEffectUseCase.ResultRequested += Reveal;
    }

    // 망치가 닿아 결과가 공개됐다. 최종 도전은 전용 연출을 쓰므로 알리지 않는다.
    public event Action Struck;

    // 강화로 오른 현재 장비의 외형 구간이 바뀌었다. 여러 구간을 넘어도 한 번이다.
    public event Action Quenched;

    private void Reveal(EnhancePresentationPlan plan)
    {
        if (plan.Result.IsFinal || !IsNew(plan))
        {
            return;
        }
        Struck?.Invoke();
        if (IsQuenched(plan))
        {
            Quenched?.Invoke();
        }
    }

    // 파괴, 자동 보관과 자동 판매 뒤에는 다른 장비가 모루에 있다.
    private bool IsQuenched(EnhancePresentationPlan plan)
    {
        EnhanceResultDto result = plan.Result;
        if (result.IsDestroyed || result.LevelAfter <= result.LevelBefore)
        {
            return false;
        }
        if (plan.IsAutoStored || plan.AutoSale != null)
        {
            return false;
        }
        return _equipmentManager.Compare(result.LevelBefore, result.LevelAfter).IsAppearanceChanged;
    }

    // 재전송된 응답은 같은 요청 ID로 온다.
    private bool IsNew(EnhancePresentationPlan plan)
    {
        if (plan.RequestId == null)
        {
            return true;
        }
        bool isNew = plan.RequestId != _revealedId;
        _revealedId = plan.RequestId;
        return isNew;
    }
}
