using System.Linq;
using Cysharp.Threading.Tasks;

// 강화와 판매의 결과를 튜토리얼 안내 조건으로 바꿔 알린다. 구매와 화면 진입은 각 화면이 알린다.
public class WatchTutorialUseCase
{
    private readonly TutorialUseCase _tutorialUseCase;

    public WatchTutorialUseCase(
        TutorialUseCase tutorialUseCase, PlayEnhanceEffectUseCase playEnhanceEffectUseCase,
        PlaySaleEffectUseCase playSaleEffectUseCase)
    {
        _tutorialUseCase = tutorialUseCase;
        // 결과를 공개할 때 알려야 타격 전에 결과가 드러나지 않는다.
        playEnhanceEffectUseCase.ResultRequested += plan => Enhance(plan.Result);
        playSaleEffectUseCase.Requested += Sell;
    }

    public void Enhance(EnhanceResultDto result)
    {
        // 신화의 서에 처음 등록하면 영구 성장을 얻는다.
        bool hasGrowth = result.CodexEvents?.Any(item => item.RegisteredIds?.Length > 0) == true;
        bool hasDestructionBuff = result.BuffEvents?.Any(IsDestructionBuff) == true;
        _tutorialUseCase.Enhanced(
            result, result.IsTutorialAdjusted, hasDestructionBuff,
            hasGrowth ? TutorialTrigger.Growth : TutorialTrigger.None);
    }

    private UniTask Sell(SaleSummary summary)
    {
        if (summary.Changes.Any(change => change.Currency == "ether" && change.Actual > 0))
        {
            _tutorialUseCase.Notify(TutorialTrigger.Ether);
        }

        return UniTask.CompletedTask;
    }

    private static bool IsDestructionBuff(BuffEventDto item)
    {
        return item.Type == "acquire" && item.Reason == "destroyed";
    }
}
