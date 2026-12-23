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

        rows.Add(new BalanceRuleDto
        {
            SystemType = "relic",
            ContentId = "relic_config",
            RuleData = JsonSerializer.Deserialize<JsonElement>(@"{""slot_count"":5}")
        });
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
        var card = new ShopCard
        {
            Slot = new ShopSlotDto { RelicId = "R06" },
            Relic = new RelicDto { RelicId = "R06" },
            Candidates = candidates["R06"]
        };
        Assert.IsTrue(card.HighlightSynergy);
        // 상점 카드에는 완성 가능 여부만 보여 주고 시너지 이름은 넣지 않는다.
        StringAssert.EndsWith("\n시너지 완성 가능", card.Description());
        card.Slot.IsPurchased = true;
        Assert.IsFalse(card.HighlightSynergy);
        StringAssert.DoesNotContain("시너지 완성 가능", card.Description());
        var dual = SynergyEvaluator.Preview(_rules, owned, "R06", "R15", 5);
        CollectionAssert.AreEqual(candidates["R06"], dual.Activated);
        var single = SynergyEvaluator.Preview(_rules, owned, "R06", "R11", 5);
        CollectionAssert.AreEqual(new[] { "S01" }, single.Activated);
        StringAssert.Contains("완성 티케의 축복, 신들의 가호 /", dual.Describe());
        StringAssert.DoesNotContain("신들의 가호", single.Describe());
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
        Assert.AreEqual("완성 없음 / 유지 티케의 축복 / 해제 신들의 가호", preview.Describe());
        CollectionAssert.AreEqual(new[] { "S01", "S03" },
            SynergyEvaluator.Active(_rules, new HashSet<string>(owned.Reverse())));
    }

    [TestCase("noNames")]
    [TestCase("missingId")]
    [TestCase("blankName")]
    public void PreviewHidesIdWhenNameIsUnavailable(string reason)
    {
        var names = new Dictionary<string, string>();
        if (reason == "blankName")
        {
            names["S01"] = " ";
        }
        var preview = new SynergyPreview
        {
            Names = reason == "noNames" ? null : names,
            Activated = new[] { "S01" },
            Maintained = new string[0],
            Deactivated = new string[0]
        };
        Assert.AreEqual("완성 알 수 없는 시너지 / 유지 없음 / 해제 없음", preview.Describe());
    }

    [Test]
    public void ReplacementShowsOnlyRetainedRelicsWithChangedAmplification()
    {
        var move = new RelicMovePreview
        {
            Before = new RelicStatSummary(new[]
            {
                new UserRelicDto { RelicId = "R01", Multiplier = 1.75m },
                new UserRelicDto { RelicId = "R15" },
                new UserRelicDto { RelicId = "R07" }
            }),
            After = new RelicStatSummary(new[]
            {
                new UserRelicDto { RelicId = "R01", Multiplier = 1m },
                new UserRelicDto { RelicId = "R06" },
                new UserRelicDto { RelicId = "R07" }
            })
        };
        var catalog = new Dictionary<string, RelicDto>
        {
            ["R01"] = new RelicDto { Name = "행운의 청동 동전" },
            ["R15"] = new RelicDto { Name = "공명의 수정" },
            ["R06"] = new RelicDto { Name = "신규 유물" },
            ["R07"] = new RelicDto { Name = "유지 유물" }
        };
        string text = new ShopReplacement(move, 10, 1, 999, catalog).DescribeAmplification();
        StringAssert.Contains("행운의 청동 동전", text);
        StringAssert.Contains("→ ×1", text);
        StringAssert.DoesNotContain("공명의 수정", text);
        StringAssert.DoesNotContain("신규 유물", text);
        StringAssert.DoesNotContain("유지 유물", text);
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
    public void ShopUseCasesPreviewWithoutChangingEquipmentOrDiscovery()
    {
        var manager = CreateManager(out var relics);
        Equip(relics, "R01", "R07", "R11", "R18", "R15");
        var candidates = new GetSynergyCandidatesUseCase(manager);
        var preview = new PreviewSynergyChangeUseCase(manager);
        var status = new GetSynergyStatusUseCase(manager);
        var offers = candidates.ExecuteAsync(new[] { "R06", "R04" }).GetAwaiter().GetResult();
        CollectionAssert.AreEqual(new[] { "S01", "S03" }, offers["R06"]);
        var both = preview.ExecuteAsync("R06", "R15").GetAwaiter().GetResult();
        var one = preview.ExecuteAsync("R06", "R11").GetAwaiter().GetResult();
        CollectionAssert.AreEqual(offers["R06"], both.Activated);
        CollectionAssert.AreEqual(new[] { "S01" }, one.Activated);
        CollectionAssert.AreEqual(new[] { "R01", "R07", "R11", "R18", "R15" }, relics.GetEquippedIds());
        var original = status.ExecuteAsync().GetAwaiter().GetResult();
        Assert.IsFalse(original.Any(s => s.IsActive || s.IsNew));
        Assert.AreEqual("R06", original.Single(s => s.SynergyId == "S03").MissingRelicId);
    }

    [Test]
    public void PurchaseAndReloadSeparateFirstCompletionFromReactivation()
    {
        var manager = CreateManager(out var relics);
        var status = new GetSynergyStatusUseCase(manager);
        Equip(relics, "R01", "R06", "R07");
        manager.ApplyPurchase(JsonSerializer.Deserialize<SynergyChangeDto>(
            @"{""discovered"":[""S01"",""S03""],""activated"":[{""synergy_id"":""S01"",""tier"":""first_completion""}],
              ""deactivated"":[],""is_dual"":false}"));
        var first = status.ExecuteAsync().GetAwaiter().GetResult();
        Assert.IsTrue(first[0].IsActive);
        Assert.IsTrue(first[0].IsNew);
        Assert.AreEqual(SynergyDiscoveryState.Revealed, first[2].Discovery);
        Assert.IsNull(first[2].EffectText);

        Equip(relics, "R01", "R07");
        manager.Restore(JsonSerializer.Deserialize<SynergyRecordDto[]>(
            @"[{""category"":""synergy"",""content_id"":""S01"",""status"":""registered"",""is_new"":false},
               {""category"":""relic"",""content_id"":""R07"",""status"":""registered""}]"),
            Array.Empty<PendingEffectDto>());
        var loaded = status.ExecuteAsync().GetAwaiter().GetResult();
        Assert.IsFalse(loaded[0].IsActive);
        Assert.AreEqual(SynergyDiscoveryState.Completed, loaded[0].Discovery);
        Assert.AreEqual(SynergyDiscoveryState.Undiscovered, loaded[2].Discovery);
        Equip(relics, "R07", "R01", "R06");
        manager.ApplyPurchase(JsonSerializer.Deserialize<SynergyChangeDto>(
            @"{""discovered"":[],""activated"":[{""synergy_id"":""S01"",""tier"":""reactivated_this_run""}],
              ""deactivated"":[],""is_dual"":false}"));
        var again = status.ExecuteAsync().GetAwaiter().GetResult();
        Assert.IsTrue(again[0].IsActive);
        Assert.IsFalse(again[0].IsNew);
        Assert.AreEqual(first[0].EffectText, again[0].EffectText);
    }

    private SynergyManager CreateManager(out RelicManager relics)
    {
        var master = new MasterDataManager(null, null, null);
        typeof(MasterDataManager).GetProperty(nameof(MasterDataManager.Rules))
            .GetSetMethod(true).Invoke(master, new object[] { _version });
        relics = new RelicManager(master, null, null);
        return new SynergyManager(master, relics);
    }

    private static void Equip(RelicManager relics, params string[] ids)
    {
        relics.Apply(new RelicChangesDto
        {
            Relics = ids.Select((id, slot) => new UserRelicDto { RelicId = id, SlotIndex = slot }).ToArray()
        });
    }

    [Test]
    public void MoveAndReloadPreservePendingUntilServerFiltersOrConsumesThem()
    {
        var master = new MasterDataManager(null, null, null);
        typeof(MasterDataManager).GetProperty(nameof(MasterDataManager.Rules)).SetValue(master, _version);
        var requests = new RequestStatusManager();
        var relics = new RelicManager(master, null, requests);
        var manager = new SynergyManager(master, relics);
        var run = new RunStateManager(new CurrencyManager(master), new EquipmentManager(master), relics,
            manager, new BuffManager(requests, new BuffTimer(() => 0)), null);
        const string Weapon = "00000000-0000-0000-0000-000000000001";
        var effects = manager.Effects.Where(e => e.PendingEffectId != null).OrderBy(e => e.PendingEffectId)
            .Select((e, index) => new
            {
                effect_id = e.PendingEffectId,
                source_synergy_id = e.SynergyId,
                effect_type = e.EffectType,
                value = e.Value,
                remaining_uses = 1,
                owner_type = e.PendingEffectId == "SB04" ? "equipment" : "player",
                equipment_instance_id = e.PendingEffectId == "SB04" ? Weapon : null,
                granted_at = "2026-12-23T00:00:00Z",
                acquired_order = 3000000000L + index
            }).ToArray();
        var moved = JsonSerializer.Deserialize<JsonElement>(@"{
            ""relics"":[{""slot_index"":0,""relic_id"":""R01"",""multiplier"":1},
                {""slot_index"":1,""relic_id"":""R06""},{""slot_index"":2,""relic_id"":""R07""},
                {""slot_index"":4,""relic_id"":""R15""}],
            ""enhance"":{""target_level"":15,""preview"":{""cost"":0,""is_free"":true}}}");
        var snapshot = JsonSerializer.SerializeToElement(new
        {
            relics = moved.GetProperty("relics"),
            enhance = moved.GetProperty("enhance"),
            synergy = new { active_ids = new[] { "S01" }, pending = effects },
            synergy_records = new[] { new { category = "synergy", content_id = "S01", status = "registered", is_new = false } }
        });
        void Check(params string[] ids)
        {
            CollectionAssert.AreEqual(ids, manager.Pending.Select(p => p.EffectId));
            var active = manager.GetStatus().Single(s => s.IsActive);
            Assert.AreEqual("S01", active.SynergyId);
            Assert.IsFalse(active.IsNew);
        }
        void Update(params string[] ids)
        {
            var state = JsonSerializer.SerializeToElement(new
            {
                synergy = new { active_ids = new[] { "S01" }, pending = effects.Where(e => ids.Contains(e.effect_id)) }
            });
            run.Apply(state);
            run.Apply(state);
            Check(ids);
        }

        run.Restore(snapshot);
        run.Apply(moved);
        run.Apply(moved);
        Check("SB01", "SB02", "SB03", "SB04");
        run.Restore(snapshot);
        Check("SB01", "SB02", "SB03", "SB04");
        Assert.AreEqual(3000000003L, manager.Pending.Last().AcquiredOrder);
        Assert.AreEqual(Weapon, manager.Pending.Last().EquipmentInstanceId);
        Assert.IsTrue(relics.EnhancePreview.GetProperty("preview").GetProperty("is_free").GetBoolean());

        // SB04는 장비 보관 중 응답에서 빠지고 해당 장비를 다시 장착하면 돌아온다.
        Update("SB01", "SB02", "SB03");
        Update("SB01", "SB02", "SB03", "SB04");
        Assert.AreEqual(Weapon, manager.Pending.Last().EquipmentInstanceId);
        // 보장 대성공과 무료 강화를 쓴 뒤 미소모 효과만 남고, 다음 소비 후에는 비워진다.
        Update("SB01", "SB03");
        Update();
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
