using System.Collections.Generic;
using System.Linq;

// 버프 툴팁에 이름과 효과 설명을 넘긴다. 일시 효과는 파괴 버프, 시너지, 유물에서 온다.
public class GetBuffInfoUseCase
{
    private const string Destruction = "destruction";
    private const string Synergy = "synergy";

    private readonly MasterDataManager _masterDataManager;

    public GetBuffInfoUseCase(MasterDataManager masterDataManager)
    {
        _masterDataManager = masterDataManager;
    }

    public string GetName(BuffStateDto buff)
    {
        return buff.SourceType switch
        {
            Destruction => GetDefinition(buff.SourceId).Name,
            Synergy => Read<SynergyDto>("synergy", "synergies")
                .First(synergy => synergy.SynergyId == GetSynergyEffect(buff.SourceId).SynergyId).Name,
            _ => GetRelic(buff.SourceId).Name
        };
    }

    public string GetEffect(BuffStateDto buff)
    {
        if (buff.SourceType == Destruction)
        {
            decimal? value = Read<BuffLevelDto>("buff", "buff_levels")
                .Where(level => level.BuffId == buff.SourceId).First(level => level.Level == buff.Level).EffectValue;
            return BuffEffectText.Get(GetDefinition(buff.SourceId).EffectType, value ?? 0);
        }

        if (buff.SourceType == Synergy)
        {
            SynergyEffectDto effect = GetSynergyEffect(buff.SourceId);
            return BuffEffectText.Get(effect.EffectType, effect.Value);
        }

        return GetRelic(buff.SourceId).EffectText;
    }

    private BuffDefinitionDto GetDefinition(string buffId)
    {
        return Read<BuffDefinitionDto>("buff", "buff_definitions").First(buff => buff.BuffId == buffId);
    }

    private SynergyEffectDto GetSynergyEffect(string effectId)
    {
        return Read<SynergyEffectDto>("synergy", "synergy_effects").First(effect => effect.PendingEffectId == effectId);
    }

    private RelicDto GetRelic(string relicId)
    {
        return Read<RelicDto>("relic", "relics").First(relic => relic.RelicId == relicId);
    }

    private IEnumerable<T> Read<T>(string systemType, string contentId)
    {
        return _masterDataManager.Rules.GetAll(systemType, contentId).Select(BalanceRuleSet.Read<T>);
    }
}
