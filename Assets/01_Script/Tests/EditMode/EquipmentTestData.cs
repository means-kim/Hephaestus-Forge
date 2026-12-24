using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

// 서버의 장비 규칙과 같은 구간을 가진 시험 데이터
public static class EquipmentTestData
{
    private static readonly (string Grade, int MinLevel, int MaxLevel)[] Grades =
    {
        ("common", 0, 4), ("uncommon", 5, 14), ("rare", 15, 29), ("epic", 30, 49), ("legendary", 50, 74),
        ("mythic", 75, 99), ("transcendent", 100, 100)
    };

    public static EquipmentConfigDto CreateConfig()
    {
        return new EquipmentConfigDto
        {
            MaxLevel = 100,
            AppearanceInterval = 5,
            GlowEmissionGain = 0.4f,
            GlowScaleGain = 0.2f,
            NewEquipmentDuration = 0.25f
        };
    }

    public static List<EquipmentDefinitionDto> CreateDefinitions()
    {
        return Enumerable.Range(0, 21).Select(index => new EquipmentDefinitionDto
        {
            EquipmentId = $"EQ-{index + 1:000}",
            AppearanceIndex = index,
            Name = $"Equipment {index}",
            AssetKey = $"equipment_{(index % 20) + 1:000}",
            DisplayScale = 1,
            BaseEmission = index < 3 ? 0 : 0.5f
        }).ToList();
    }

    public static List<EquipmentGradeDto> CreateGrades()
    {
        return Grades.Select((grade, index) => new EquipmentGradeDto
        {
            Grade = grade.Grade,
            DisplayName = grade.Grade,
            MinLevel = grade.MinLevel,
            MaxLevel = grade.MaxLevel,
            ColorHex = index == 0 ? "#929292" : "#34D5BF",
            EnableAura = index >= 2,
            FrameAssetKey = $"frame_{grade.Grade}"
        }).ToList();
    }

    public static EquipmentAppearanceResolver CreateResolver()
    {
        return new EquipmentAppearanceResolver(CreateDefinitions(), CreateGrades(), CreateConfig().AppearanceInterval);
    }

    // 서버 없이 장비 규칙만 넣은 기획 데이터
    public static MasterDataManager CreateMasterData()
    {
        List<BalanceRuleDto> rules = CreateDefinitions()
            .Select(definition => CreateRule(EquipmentDefinitionDto.ContentId, definition.AppearanceIndex, definition))
            .Concat(CreateGrades().Select((grade, index) => CreateRule(EquipmentGradeDto.ContentId, index, grade)))
            .Append(CreateRule(EquipmentConfigDto.ContentId, 0, CreateConfig()))
            .ToList();
        var masterDataManager = new MasterDataManager(null, null, null);
        typeof(MasterDataManager).GetProperty(nameof(MasterDataManager.Rules))
            .GetSetMethod(true).Invoke(masterDataManager, new object[] { new BalanceRuleSet("test", rules) });
        return masterDataManager;
    }

    private static BalanceRuleDto CreateRule<T>(string contentId, int level, T data)
    {
        return new BalanceRuleDto
        {
            SystemType = EquipmentConfigDto.SystemType,
            ContentId = contentId,
            RuleLevel = level,
            RuleData = JsonSerializer.SerializeToElement(data)
        };
    }
}
