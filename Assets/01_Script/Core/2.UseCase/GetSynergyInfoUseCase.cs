using System.Linq;

// 시너지 화면에 시너지의 기획 정보와 발견 전에 보일 힌트를 넘긴다.
public class GetSynergyInfoUseCase
{
    private readonly MasterDataManager _masterDataManager;

    public GetSynergyInfoUseCase(MasterDataManager masterDataManager)
    {
        _masterDataManager = masterDataManager;
    }

    public SynergyConfigDto Config => _masterDataManager.Rules.Get<SynergyConfigDto>("synergy", "synergy_config");

    public SynergyDto GetSynergy(string synergyId)
    {
        return _masterDataManager.Rules.GetAll("synergy", "synergies").Select(BalanceRuleSet.Read<SynergyDto>)
            .First(synergy => synergy.SynergyId == synergyId);
    }

    // 도감의 힌트와 같은 문구를 쓴다.
    public string GetHint(string synergyId)
    {
        return _masterDataManager.Rules.GetAll("codex", "codex_items").Select(BalanceRuleSet.Read<CodexItemDto>)
            .First(item => item.ContentId == synergyId).Hint;
    }
}
