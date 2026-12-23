using System;
using System.Collections;
using System.Collections.Generic;
using System.Text.Json;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEngine.TestTools;

public class MasterDataManagerTests
{
    [UnityTest]
    public IEnumerator 콤보_규칙이_빠진_회차로_교체하지_않고_다시_조회한다() => UniTask.ToCoroutine(async () =>
    {
        var repository = new RulesRepository();
        var requests = new RequestManager(new RequestStatusManager());
        var master = new MasterDataManager(repository, new AuthManager(new Session(), null, requests), requests);
        repository.SetTiers(0, 3, 5, 7, 10);
        await master.LoadAsync("0.1.0");
        var previous = master.Rules;

        repository.SetTiers();
        try
        {
            await master.LoadAsync("B");
            Assert.Fail("콤보 규칙 누락");
        }
        catch (KeyNotFoundException error)
        {
            Assert.That(error.Message, Does.Contain(EnhanceComboTierDto.ContentId));
        }
        Assert.That(master.Rules, Is.SameAs(previous));

        repository.SetTiers(0, 1, 5, 10, 20, 30, 50);
        await master.LoadAsync("B");
        Assert.That(master.Rules.VersionId, Is.EqualTo("B"));
        Assert.That(ComboTier.Get(ComboTier.Read(master.Rules), 50), Is.EqualTo(6));
    });

    [UnityTest]
    public IEnumerator 부분_누락과_중복_단계는_기존_규칙을_덮지_않는다() => UniTask.ToCoroutine(async () =>
    {
        var repository = new RulesRepository();
        var requests = new RequestManager(new RequestStatusManager());
        var master = new MasterDataManager(repository, new AuthManager(new Session(), null, requests), requests);
        repository.SetTiers(0, 3, 5, 7, 10);
        Assert.AreEqual(544, repository.Rows.Count);
        await master.LoadAsync("0.1.0");
        var previous = master.Rules;
        repository.SetTiers(0, 1, 5, 10, 20, 30, 50);
        Assert.AreEqual(546, repository.Rows.Count);
        var last = repository.Rows.Find(row => row.ContentId == "enhance_combo_tiers" && row.RuleLevel == 6);
        repository.Rows.Remove(last);
        await RejectAsync();
        repository.Rows.Add(last);
        var effect = repository.Rows.Find(row => row.ContentId == "relic_effects" && row.RuleLevel == 173);
        effect.RuleLevel = 172;
        await RejectAsync();
        effect.RuleLevel = 173;
        var first = repository.Rows.Find(row => row.ContentId == "enhance_combo_tiers" && row.RuleLevel == 0);
        first.RuleData = JsonSerializer.SerializeToElement(new { tier = 0 });
        await RejectAsync();
        first.RuleData = JsonSerializer.SerializeToElement(new { tier = 0, min_combo = 0 });
        effect.RuleData = JsonSerializer.SerializeToElement(new { });
        await RejectAsync();
        effect.RuleData = JsonSerializer.SerializeToElement(new { effect = 1 });
        repository.Rows.Add(new BalanceRuleDto { SystemType = "other", ContentId = "additional" });
        await master.LoadAsync("0.1.1");
        await master.LoadAsync("0.1.1");
        Assert.AreEqual(6, repository.Loads);
        Assert.AreEqual("0.1.1", master.Rules.VersionId);

        async UniTask RejectAsync()
        {
            try
            {
                await master.LoadAsync("0.1.1");
                Assert.Fail("불완전한 규칙을 채택했습니다.");
            }
            catch (InvalidOperationException)
            {
                Assert.That(master.Rules, Is.SameAs(previous));
            }
        }
    });

    private sealed class Session : AuthRepository
    {
        public Session() : base(null) { }
        public override DateTime? SessionExpiresAt => null;
    }

    private sealed class RulesRepository : MasterDataRepository
    {
        public List<BalanceRuleDto> Rows { get; } = new();
        public int Loads { get; private set; }
        public RulesRepository() : base(null) { }

        public override UniTask<List<BalanceRuleDto>> LoadRulesAsync(string balanceVersionId)
        {
            Loads++;
            return UniTask.FromResult(Rows);
        }

        public void SetTiers(params int[] thresholds)
        {
            Rows.Clear();
            var data = JsonSerializer.SerializeToElement(new { value = 1 });
            foreach (var (system, content, levels) in BalanceRuleSet.RequiredLevels("0.1.1"))
            {
                if (content == EnhanceComboTierDto.ContentId)
                {
                    continue;
                }
                foreach (int level in levels)
                {
                    Rows.Add(new BalanceRuleDto
                    {
                        SystemType = system,
                        ContentId = content,
                        RuleLevel = level,
                        RuleData = data
                    });
                }
            }
            for (int i = 0; i < thresholds.Length; i++)
            {
                Rows.Add(new BalanceRuleDto
                {
                    SystemType = EnhanceConfigDto.SystemType,
                    ContentId = EnhanceComboTierDto.ContentId,
                    RuleLevel = i,
                    RuleData = JsonSerializer.SerializeToElement(new { tier = i, min_combo = thresholds[i] })
                });
            }
        }
    }
}
