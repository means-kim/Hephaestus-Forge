using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

public class SynergyTests
{
    private SynergyDto[] _rules;
    private BalanceRuleSet _version;
    private readonly Dictionary<string, SynergyRecordDto> _records = new Dictionary<string, SynergyRecordDto>();

    [OneTimeSetUp]
    public void LoadRules()
    {
        // 서버 실행 없이 마이그레이션에 포함된 기획 JSON만 대조한다.
        var rows = new List<BalanceRuleDto>();
        string path = Path.Combine(Application.dataPath, "../supabase/migrations/20261222180000_synergy_rules.sql");
        foreach (var line in File.ReadLines(path))
        {
            var match = Regex.Match(line, @"'synergy','(\w+)',(\d+),'(\{.*\})'");
            if (match.Success)
            {
                rows.Add(new BalanceRuleDto
                {
                    SystemType = "synergy",
                    ContentId = match.Groups[1].Value,
                    RuleLevel = int.Parse(match.Groups[2].Value),
                    RuleData = JsonSerializer.Deserialize<JsonElement>(match.Groups[3].Value)
                });
            }
        }

        _version = new BalanceRuleSet("0.1.0", rows);
        _rules = _version.GetAll("synergy", "synergies").Select(BalanceRuleSet.Read<SynergyDto>).ToArray();
    }

    [Test]
    public void CatalogMatchesDesign()
    {
        CollectionAssert.AreEqual(new[] { "R01,R06,R07", "R04,R10,R17", "R06,R11,R18",
            "R05,R07,R16", "R08,R14,R17", "R01,R16,R20" },
            _rules.Select(rule => string.Join(",", rule.RequiredRelicIds)));
        CollectionAssert.AreEqual(new[] { 3, 13, 13, 6, 13, 13 }, _rules.Select(rule => rule.MinCost));
        var effects = _version.GetAll("synergy", "synergy_effects").Select(BalanceRuleSet.Read<SynergyEffectDto>).ToArray();
        Assert.AreEqual(14, effects.Length);
        CollectionAssert.AreEqual(new[] { "success_rate_bonus", "inherit_level" },
            effects.Where(e => e.AppliesToFinal).Select(e => e.EffectType));
        CollectionAssert.AreEqual(new[] { "SB01", "SB02", "SB03", "SB04" },
            effects.Select(e => e.PendingEffectId).Where(id => id != null));
        var config = _version.Get<SynergyConfigDto>("synergy", "synergy_config");
        Assert.AreEqual(1.5m, config.FirstCompletionDuration);
        Assert.AreEqual(0.5m, config.CompletedBeforeDuration);
        Assert.AreEqual(0.3m, config.ReactivationDuration);
    }

    [Test]
    public void AllLoadoutsHaveAtMostTwoSynergies()
    {
        var pairs = new HashSet<string>();
        var owned = new HashSet<string>();
        int count = 0;

        void Visit(int next)
        {
            count++;
            var active = SynergyEvaluator.Active(_rules, owned);
            if (active.Length > 2)
            {
                Assert.Fail(string.Join(",", owned));
            }

            if (active.Length == 2)
            {
                pairs.Add(string.Join("+", active));
            }

            if (owned.Count == 5)
            {
                return;
            }

            for (int i = next; i <= 20; i++)
            {
                string id = $"R{i:00}";
                owned.Add(id);
                Visit(i + 1);
                owned.Remove(id);
            }
        }

        Visit(1);
        Assert.AreEqual(21700, count);
        CollectionAssert.AreEquivalent(new[] { "S01+S03", "S01+S04", "S01+S06", "S02+S05", "S04+S06" }, pairs);
    }

    [Test]
    public void MissingRelicCanCompleteTwoButReplacementCanBreakOne()
    {
        string[] owned = { "R01", "R07", "R11", "R18", "R15" };
        var status = SynergyEvaluator.Evaluate(_rules, owned.Reverse(), _records);
        var candidates = SynergyEvaluator.Candidates(status, new[] { "R06", "R06", "R12" });
        Assert.AreEqual(1, candidates.Count);
        CollectionAssert.AreEqual(new[] { "S01", "S03" }, candidates["R06"]);
        var dual = SynergyEvaluator.Preview(_rules, owned, "R06", "R15", 5);
        CollectionAssert.AreEqual(candidates["R06"], dual.Activated);
        var single = SynergyEvaluator.Preview(_rules, owned, "R06", "R11", 5);
        CollectionAssert.AreEqual(new[] { "S01" }, single.Activated);
        Assert.Throws<ArgumentException>(() => SynergyEvaluator.Preview(_rules, owned, "R06", null, 5));
    }

    [Test]
    public void PreviewSeparatesMaintainedAndLost()
    {
        string[] owned = { "R01", "R06", "R07", "R11", "R18" };
        var preview = SynergyEvaluator.Preview(_rules, owned, "R04", "R11", 5);
        CollectionAssert.AreEqual(new[] { "S01" }, preview.Maintained);
        CollectionAssert.AreEqual(new[] { "S03" }, preview.Deactivated);
        CollectionAssert.IsEmpty(preview.Activated);
        CollectionAssert.AreEqual(new[] { "S01", "S03" },
            SynergyEvaluator.Active(_rules, new HashSet<string>(owned.Reverse())));
    }

    [Test]
    public void DiscoveryIsIndependentOfActiveState()
    {
        var records = new Dictionary<string, SynergyRecordDto>
        {
            ["S01"] = new SynergyRecordDto { Status = "registered", IsNew = true },
            ["S03"] = new SynergyRecordDto { Status = "discovered" }
        };
        var status = SynergyEvaluator.Evaluate(_rules, new[] { "R06", "R06" }, records);
        Assert.AreEqual(SynergyDiscoveryState.Completed, status[0].Discovery);
        Assert.IsFalse(status[0].IsActive);
        Assert.IsTrue(status[0].IsNew);
        Assert.IsNotNull(status[0].EffectText);
        Assert.AreEqual(SynergyDiscoveryState.Revealed, status[2].Discovery);
        Assert.AreEqual(1, status[2].OwnedCount);
        Assert.IsNull(status[2].EffectText);
        Assert.IsNull(status[2].Description);
        Assert.AreEqual(SynergyDiscoveryState.Undiscovered, status[1].Discovery);
    }

    [Test]
    public void RestoreKeepsEquipmentBindingAndAcquisitionOrder()
    {
        var manager = new SynergyManager(null, null);
        var pending = JsonSerializer.Deserialize<PendingEffectDto[]>(
            @"[{""effect_id"":""SB04"",""equipment_instance_id"":""weapon"",""remaining_uses"":1,""acquired_order"":8},
               {""effect_id"":""SB02"",""remaining_uses"":1,""acquired_order"":5}]");
        manager.Restore(Array.Empty<SynergyRecordDto>(), pending);
        Assert.AreEqual("SB02", manager.Pending[0].EffectId);
        Assert.AreEqual("weapon", manager.Pending[1].EquipmentInstanceId);
        manager.ApplyPending(Array.Empty<PendingEffectDto>());
        Assert.IsEmpty(manager.Pending);
    }
}
