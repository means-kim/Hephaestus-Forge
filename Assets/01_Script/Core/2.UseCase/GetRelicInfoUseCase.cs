using System.Collections.Generic;
using System.Linq;

// 유물 화면에 유물, 등급과 활성 시너지의 기획 정보를 넘긴다.
public class GetRelicInfoUseCase
{
    private readonly MasterDataManager _masterDataManager;
    private readonly SynergyManager _synergyManager;

    public GetRelicInfoUseCase(MasterDataManager masterDataManager, SynergyManager synergyManager)
    {
        _masterDataManager = masterDataManager;
        _synergyManager = synergyManager;
    }

    public RelicDto GetRelic(string relicId)
    {
        return Read<RelicDto>("relic", "relics").First(relic => relic.RelicId == relicId);
    }

    public RelicGradeDto GetGrade(string grade)
    {
        return Read<RelicGradeDto>("relic", "relic_grades").First(rule => rule.Grade == grade);
    }

    // 이 유물이 들어간 등록된 활성 시너지의 이름과 효과. 없으면 빈 문자열이다.
    public string GetActiveSynergies(string relicId)
    {
        var activeIds = _synergyManager.GetStatus()
            .Where(status => status.IsActive && status.Discovery == SynergyDiscoveryState.Completed)
            .Select(status => status.SynergyId).ToHashSet();
        IEnumerable<string> texts = Read<SynergyDto>("synergy", "synergies")
            .Where(synergy => activeIds.Contains(synergy.SynergyId) && synergy.RequiredRelicIds.Contains(relicId))
            .Select(synergy => $"{synergy.Name}: {synergy.EffectText}");
        return string.Join("\n", texts);
    }

    private IEnumerable<T> Read<T>(string systemType, string contentId)
    {
        return _masterDataManager.Rules.GetAll(systemType, contentId).Select(BalanceRuleSet.Read<T>);
    }
}
