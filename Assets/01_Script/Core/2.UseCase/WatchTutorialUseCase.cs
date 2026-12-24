using System.Collections.Generic;
using System.Linq;
using Cysharp.Threading.Tasks;

// 강화와 판매의 결과를 튜토리얼 안내 조건으로 바꿔 알린다. 구매와 화면 진입은 각 화면이 알린다.
public class WatchTutorialUseCase
{
    private const string AutoSale = "auto_sale";

    private readonly TutorialUseCase _tutorialUseCase;

    // 이번에 회차에 들어온 뒤 시작한 연출. 회차를 나가면 비워, 같은 검으로 이어해도 이전 결과를 받지 않는다.
    private readonly HashSet<EnhancePresentationPlan> _struck = new();
    private bool _hasSpecial;
    private bool _hasAutoSale;

    public WatchTutorialUseCase(
        TutorialUseCase tutorialUseCase, PlayEnhanceEffectUseCase playEnhanceEffectUseCase,
        PlaySaleEffectUseCase playSaleEffectUseCase)
    {
        _tutorialUseCase = tutorialUseCase;
        _tutorialUseCase.Left += Forget;
        playEnhanceEffectUseCase.SpecialRequested += BeginSpecial;
        playEnhanceEffectUseCase.StrikeRequested += Strike;
        // 결과를 공개할 때 알려야 타격 전에 결과가 드러나지 않는다.
        playEnhanceEffectUseCase.ResultRequested += Reveal;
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

    private void Reveal(EnhancePresentationPlan plan)
    {
        bool isCurrent = plan.HasSpecialBeforeStrike ? _hasSpecial : _struck.Remove(plan);
        if (!isCurrent)
        {
            return;
        }

        _hasAutoSale = plan.AutoSale != null;
        Enhance(plan.Result);
    }

    // 특수 연출이 먼저 나오면 타격 신호가 회차 밖에서 오거나 아예 오지 않을 수 있어 특수 연출의 시작을 본다.
    private void Strike(EnhancePresentationPlan plan)
    {
        if (!plan.HasSpecialBeforeStrike)
        {
            _struck.Add(plan);
        }
    }

    private UniTask BeginSpecial(int level)
    {
        _hasSpecial = true;
        return UniTask.CompletedTask;
    }

    private void Forget()
    {
        _struck.Clear();
        _hasSpecial = false;
        _hasAutoSale = false;
    }

    private UniTask Sell(SaleSummary summary)
    {
        // 자동 판매는 강화 결과보다 늦게 오므로 그 결과를 받은 회차에서만 알린다.
        if (!_hasAutoSale && summary.Changes.Any(change => change.Reason == AutoSale))
        {
            return UniTask.CompletedTask;
        }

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
