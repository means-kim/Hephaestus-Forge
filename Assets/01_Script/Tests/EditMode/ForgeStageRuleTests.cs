using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using NUnit.Framework;

public class ForgeStageRuleTests
{
    // 지금 서버처럼 required_level만 있는 버전은 단계 번호를 그대로 쓴다.
    [TestCase("{}", false)]
    [TestCase("{\"presentation_key\":null}", false)]
    [TestCase("{\"presentation_key\":\"BG09\"}", true)]
    [TestCase("{\"presentation_key\":5}", true)]
    public void UnregisteredOrInvalidKeysKeepStageNumbers(string data, bool hasError)
    {
        var rows = Enumerable.Range(1, 8).Select(stage => CreateRow(stage, data));
        AssertDefault(ForgeStageRuleSet.Read(new BalanceRuleSet("test", rows)), hasError);
    }

    [Test]
    public void MissingRulesKeepStageNumbers()
    {
        AssertDefault(ForgeStageRuleSet.Read(null), false);
        AssertDefault(ForgeStageRuleSet.Read(new BalanceRuleSet("test", new BalanceRuleDto[0])), false);
    }

    // 일부 누락, 단계 수 부족, 역행, BG08 앞당김과 누락은 전체를 기본값으로 되돌린다.
    [TestCase("1,2,3,4,5,6,7,0")]
    [TestCase("1,2,3,4,5,6,8")]
    [TestCase("1,2,4,3,5,6,7,8")]
    [TestCase("1,2,3,4,5,6,8,8")]
    [TestCase("1,2,3,4,5,6,7,7")]
    public void UnusableOrderKeepsStageNumbers(string keys)
    {
        AssertDefault(ForgeStageRuleSet.Read(CreateBalance("test", keys)), true);
    }

    [Test]
    public void StageFollowsRunVersion()
    {
        var master = new MasterDataManager(null, null, null);
        var status = new RequestStatusManager();
        var buffs = new BuffManager(status, new BuffTimer(() => 0));
        var relics = new RelicManager(master, null, status);
        var run = new RunStateManager(
            new CurrencyManager(master), new EquipmentManager(master), relics, new SynergyManager(master, relics), buffs, null);
        var stages = new GetForgeStageUseCase(run, master);
        var shown = new List<(int, bool)>();
        stages.Changed += (stage, isRaised) => shown.Add((stage, isRaised));

        SetRules(master, CreateBalance("confirmed", "1,2,3,4,5,6,7,8"));
        run.Restore(Progress(3));
        run.Apply(Progress(7));
        run.Apply(Progress(5));
        // 다음 회차가 다른 버전이면 그 버전의 키를 쓴다.
        SetRules(master, CreateBalance("changed", "1,1,2,4,5,6,7,8"));
        run.Restore(Progress(3));
        run.Apply(Progress(8));
        CollectionAssert.AreEqual(new[] { (3, false), (7, true), (2, false), (8, true) }, shown);
        Assert.AreEqual(8, run.ForgeStage);
    }

    private static void AssertDefault(ForgeStageRuleSet rules, bool hasError)
    {
        Assert.AreEqual(hasError, rules.Error != null);
        CollectionAssert.AreEqual(Enumerable.Range(0, 10), Enumerable.Range(0, 10).Select(rules.GetPresentation));
    }

    // 0은 키가 없는 행이다.
    private static BalanceRuleSet CreateBalance(string version, string keys)
    {
        var rows = keys.Split(',').Select((key, index) =>
            CreateRow(index + 1, key == "0" ? "{}" : $"{{\"presentation_key\":\"BG0{key}\"}}"));
        return new BalanceRuleSet(version, rows);
    }

    private static BalanceRuleDto CreateRow(int stage, string data) => new()
    {
        SystemType = ForgeStageRuleDto.SystemType,
        ContentId = ForgeStageRuleDto.ContentId,
        RuleLevel = stage,
        RuleData = JsonSerializer.Deserialize<JsonElement>(data)
    };

    private static JsonElement Progress(int stage) =>
        JsonSerializer.SerializeToElement(new { run = new { forge_stage = stage, highest_level = 0 } });

    private static void SetRules(MasterDataManager master, BalanceRuleSet rules)
    {
        typeof(MasterDataManager).GetProperty(nameof(MasterDataManager.Rules)).GetSetMethod(true)
            .Invoke(master, new object[] { rules });
    }
}
