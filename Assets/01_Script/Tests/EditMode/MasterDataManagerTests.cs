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
        await master.LoadAsync("A");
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

    private sealed class Session : AuthRepository
    {
        public Session() : base(null) { }
        public override DateTime? SessionExpiresAt => null;
    }

    private sealed class RulesRepository : MasterDataRepository
    {
        private readonly List<BalanceRuleDto> _rows = new();
        public RulesRepository() : base(null) { }

        public override UniTask<List<BalanceRuleDto>> LoadRulesAsync(string balanceVersionId) => UniTask.FromResult(_rows);

        public void SetTiers(params int[] thresholds)
        {
            _rows.Clear();
            _rows.Add(new BalanceRuleDto { SystemType = "other", ContentId = "other" });
            for (int i = 0; i < thresholds.Length; i++)
            {
                _rows.Add(new BalanceRuleDto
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
