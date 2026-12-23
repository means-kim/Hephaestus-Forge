using System.Collections.Generic;
using System.Text.Json;
using NUnit.Framework;

// 버프 툴팁의 이름과 효과가 출처별 기획 데이터에서 나오는지 확인한다.
public class BuffInfoTests
{
    private GetBuffInfoUseCase _useCase;

    [SetUp]
    public void SetUp()
    {
        MasterDataManager masterData = EquipmentTestData.CreateMasterData();
        var rules = new List<BalanceRuleDto>
        {
            Rule("buff", "buff_definitions", 1, new BuffDefinitionDto { BuffId = "B01", Name = "니케의 승전가", EffectType = "success_add" }),
            Rule("buff", "buff_definitions", 5, new BuffDefinitionDto { BuffId = "B05", Name = "아폴론의 신탁", EffectType = "guaranteed_success" }),
            Rule("buff", "buff_levels", 12, new BuffLevelDto { BuffId = "B01", Level = 2, EffectValue = 0.08m }),
            Rule("buff", "buff_levels", 13, new BuffLevelDto { BuffId = "B01", Level = 3, EffectValue = 0.12m }),
            Rule("buff", "buff_levels", 51, new BuffLevelDto { BuffId = "B05", Level = 1 }),
            Rule("synergy", "synergies", 2, new SynergyDto { SynergyId = "S02", Name = "시너지 이름" }),
            Rule("synergy", "synergy_effects", 1, new SynergyEffectDto { SynergyId = "S02", EffectType = "break_rate_bonus", Value = 0.05m }),
            Rule("synergy", "synergy_effects", 2, new SynergyEffectDto
            {
                SynergyId = "S02", EffectType = "next_great_success_bonus", Value = 0.2m, PendingEffectId = "SB01"
            }),
            Rule("relic", "relics", 12, new RelicDto { RelicId = "R12", Name = "헤르메스의 날개", EffectText = "유물 효과" })
        };
        typeof(MasterDataManager).GetProperty(nameof(MasterDataManager.Rules))
            .GetSetMethod(true).Invoke(masterData, new object[] { new BalanceRuleSet("test", rules) });
        _useCase = new GetBuffInfoUseCase(masterData);
    }

    [TestCase("destruction", "B01", 3, "니케의 승전가", "강화 성공 확률이 12%p 증가합니다.")]
    [TestCase("destruction", "B05", 1, "아폴론의 신탁", "일반 강화가 반드시 성공합니다.")]
    [TestCase("synergy", "SB01", null, "시너지 이름", "다음 강화의 대성공 확률이 20%p 증가합니다.")]
    [TestCase("relic", "R12", null, "헤르메스의 날개", "유물 효과")]
    public void 출처에_맞는_이름과_효과를_보여_준다(string type, string id, int? level, string name, string effect)
    {
        var buff = new BuffStateDto { SourceType = type, SourceId = id, Level = level };

        Assert.That(_useCase.GetName(buff), Is.EqualTo(name));
        Assert.That(_useCase.GetEffect(buff), Is.EqualTo(effect));
    }

    private static BalanceRuleDto Rule<T>(string systemType, string contentId, int level, T data)
    {
        return new BalanceRuleDto
        {
            SystemType = systemType,
            ContentId = contentId,
            RuleLevel = level,
            RuleData = JsonSerializer.SerializeToElement(data)
        };
    }
}
