using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;

public class CodexTests
{
    private MasterDataManager _master;
    private CodexItemDto[] _items;

    [OneTimeSetUp]
    public void Setup()
    {
        var rows = new List<BalanceRuleDto>();
        string path = Path.Combine(Application.dataPath, "../supabase/migrations/20261222201000_codex_rules.sql");
        foreach (var line in File.ReadLines(path))
        {
            var match = Regex.Match(line, @"'codex','(\w+)',(\d+),'(\{.*\})'");
            if (match.Success)
            {
                rows.Add(new BalanceRuleDto
                {
                    SystemType = "codex",
                    ContentId = match.Groups[1].Value,
                    RuleLevel = int.Parse(match.Groups[2].Value),
                    RuleData = JsonSerializer.Deserialize<JsonElement>(match.Groups[3].Value)
                });
            }
        }

        var rules = new BalanceRuleSet("0.1.0", rows);
        _items = rules.GetAll("codex", "codex_items").Select(BalanceRuleSet.Read<CodexItemDto>).ToArray();
        foreach (var item in _items.Where(i => i.Category == "relic"))
        {
            rows.Add(new BalanceRuleDto
            {
                SystemType = "relic",
                ContentId = "relics",
                RuleLevel = item.SortOrder,
                RuleData = JsonSerializer.SerializeToElement(new Dictionary<string, object>
                {
                    { "relic_id", item.ContentId }, { "name", "시험" }, { "grade", "rare" }, { "price", 4 },
                    { "asset_key", "image" }, { "effect_text", "효과" }, { "lore", "설명" }
                })
            });
        }

        string synergy = Path.Combine(Application.dataPath, "../supabase/migrations/20261222180000_synergy_rules.sql");
        foreach (string line in File.ReadLines(synergy))
        {
            var match = Regex.Match(line, @"'synergy','synergies',(\d+),'(\{.*\})'");
            if (match.Success)
            {
                rows.Add(new BalanceRuleDto
                {
                    SystemType = "synergy",
                    ContentId = "synergies",
                    RuleLevel = int.Parse(match.Groups[1].Value),
                    RuleData = JsonSerializer.Deserialize<JsonElement>(match.Groups[2].Value)
                });
            }
        }

        _master = new MasterDataManager(null, null, null);
        typeof(MasterDataManager).GetProperty(nameof(MasterDataManager.Rules))
            .GetSetMethod(true).Invoke(_master, new object[] { new BalanceRuleSet("0.1.0", rows) });
    }

    [TestCase("equipment", "EQ-", 21, 2)]
    [TestCase("relic", "R", 20, 2)]
    [TestCase("synergy", "S", 6, 1)]
    [TestCase("buff", "B", 8, 1)]
    public void CatalogMatchesSource(string category, string prefix, int count, int pages)
    {
        var items = _items.Where(i => i.Category == category).ToArray();
        Assert.AreEqual(count, items.Length);
        Assert.AreEqual(pages, (count + CodexPage.Size - 1) / CodexPage.Size);
        for (int i = 1; i <= count; i++)
        {
            var item = items[i - 1];
            string suffix = i.ToString(category == "equipment" ? "D3" : "D2");
            Assert.AreEqual(prefix + suffix, item.ContentId);
            Assert.AreEqual(prefix[0] + i.ToString("D2"), item.DisplayId);
            if (category == "equipment")
            {
                Assert.AreEqual((i - 1) * 5, item.RequiredLevel);
            }

            if (category == "relic")
            {
                Assert.AreEqual(i <= 9 ? 2 : i <= 16 ? 3 : 4, item.RareWeight);
                Assert.AreEqual(i <= 9 ? 1 : i <= 16 ? 2 : 5, item.LegendaryWeight);
            }
        }
    }

    [Test]
    public void GrowthLimitsAndOrder()
    {
        CollectionAssert.AreEqual(Enumerable.Range(1, 55), _items.Select(i => i.SortOrder));
        Assert.AreEqual(1700, _items.Sum(i => i.StartGold));
        var c = _master.Rules.Get<CodexConfigDto>("codex", "codex_config");
        Assert.AreEqual(5000, 1000 + _items.Sum(i => i.StartGold) + c.EquipmentGold + c.CompleteGold);
        Assert.AreEqual(8, c.SynergyTarget * c.SynergyEther + c.SynergyCompletionEther);
        Assert.AreEqual(0.25m, c.BuffTarget * c.BuffBonus + c.BuffCompletionBonus);
        Assert.AreEqual(2, c.RelicRefresh + c.CompleteRefresh);
    }

    [Test]
    public void ReadingPageOneClearsExistingSecondPageButNotOtherCategories()
    {
        var status = new RequestStatusManager();
        var buffs = new BuffManager(status, new BuffTimer(() => 0));
        CodexProgressDto sent = null;
        int attempts = 0;
        var repo = new CodexRepository(delta =>
        {
            sent = delta;
            return UniTask.FromResult(++attempts > 1);
        });
        var manager = new CodexManager(_master, repo, buffs, status, null);
        manager.Restore(State());
        Assert.AreEqual(2, manager.Unread);
        Assert.IsTrue(manager.Open());
        Assert.IsTrue(buffs.IsTimerPaused);
        var page = manager.Page("relic", 0);
        Assert.AreEqual(12, page.Cards.Length);
        Assert.AreEqual("???", page.Cards[0].Name);
        Assert.AreEqual(4, page.Percent);
        manager.Display("relic");
        manager.MarkCover();
        var last = manager.Page("relic", 1).Cards.Last();
        Assert.IsFalse(last.IsNew);
        Assert.AreEqual("설명", last.Description);
        Assert.AreEqual(1, manager.Unread);
        manager.FlushAsync().GetAwaiter().GetResult();
        manager.Restore(State());
        Assert.IsTrue(manager.CoverSeen);
        Assert.AreEqual(1, manager.Unread);
        manager.FlushAsync().GetAwaiter().GetResult();
        manager.FlushAsync().GetAwaiter().GetResult();
        Assert.AreEqual(2, attempts);
        CollectionAssert.AreEqual(new[] { "R20" }, sent.Seen);
        Assert.AreEqual("relic", sent.LastCategory);
        manager.Close();
        Assert.IsFalse(buffs.IsTimerPaused);
    }

    [Test]
    public void AcknowledgementCannotClearLaterChanges()
    {
        var pending = new CodexProgress();
        var state = State();
        pending.Display(state, "relic");
        var sent = pending.Capture();
        pending.Display(state, "synergy");
        pending.MarkCover(state);
        pending.Confirm(sent);
        var delta = pending.Capture();
        CollectionAssert.AreEqual(new[] { "S01" }, delta.Seen);
        Assert.IsTrue(delta.CoverSeen);
        Assert.AreEqual("synergy", delta.LastCategory);
        var incoming = State();
        incoming.Entries[0].ContentId = "R18";
        pending.Overlay(incoming);
        Assert.IsTrue(incoming.Entries[0].IsNew);
        Assert.IsFalse(incoming.Entries[1].IsNew);
    }

    [Test]
    public void DiscoveryDoesNotRevealArtworkOrLore()
    {
        var source = _master.Rules.GetAll("relic", "relics").First().RuleData;
        var entry = new CodexEntryDto { Status = "discovered" };
        var card = CodexCard.Create(_items.Single(i => i.ContentId == "R01"), entry, source);
        StringAssert.Contains("효과", card.Detail);
        Assert.IsNull(card.AssetKey);
        Assert.IsNull(card.Description);
        var synergy = CodexCard.Create(_items.Single(i => i.ContentId == "S01"), entry, source);
        StringAssert.DoesNotContain("효과", synergy.Detail);
        Assert.IsNull(synergy.Description);
    }

    [Test]
    public void ExitDuringSaveWaitsForNewBookmarkAndReadIds()
    {
        var first = new UniTaskCompletionSource<bool>();
        var sent = new List<CodexProgressDto>();
        var repo = new CodexRepository(delta =>
        {
            sent.Add(delta);
            return sent.Count == 1 ? first.Task : UniTask.FromResult(true);
        });
        var status = new RequestStatusManager();
        var manager = new CodexManager(_master, repo, new BuffManager(status, new BuffTimer(() => 0)), status, null);
        manager.Restore(State());
        manager.Open();
        manager.Display("relic");
        var periodic = manager.FlushAsync();
        manager.Display("synergy");
        var exit = manager.FlushAsync();
        Assert.AreEqual(UniTaskStatus.Pending, exit.Status);
        Assert.AreEqual(1, sent.Count);
        first.TrySetResult(true);
        periodic.GetAwaiter().GetResult();
        exit.GetAwaiter().GetResult();
        Assert.AreEqual(2, sent.Count);
        CollectionAssert.AreEqual(new[] { "R20" }, sent[0].Seen);
        CollectionAssert.AreEqual(new[] { "S01" }, sent[1].Seen);
        Assert.AreEqual("synergy", sent[1].LastCategory);
        manager.Close();
    }

    [Test]
    public void LostResponseRetriesOnlyWithinOriginalAccount()
    {
        int attempts = 0;
        var repo = new CodexRepository(delta =>
        {
            CollectionAssert.AreEqual(new[] { "R20" }, delta.Seen);
            return ++attempts == 1 ? UniTask.FromException<bool>(new TimeoutException()) : UniTask.FromResult(true);
        });
        var status = new RequestStatusManager();
        var buffs = new BuffManager(status, new BuffTimer(() => 0));
        var original = new CodexManager(_master, repo, buffs, status, null);
        original.Restore(State());
        original.Open();
        original.Display("relic");
        Assert.Throws<TimeoutException>(() => original.FlushAsync().GetAwaiter().GetResult());
        original.Close();
        var other = new CodexManager(_master, repo, buffs, status, null);
        other.Restore(State());
        other.FlushAsync().GetAwaiter().GetResult();
        Assert.AreEqual(1, attempts);
        Assert.AreEqual(2, other.Unread);
        original.FlushAsync().GetAwaiter().GetResult();
        Assert.AreEqual(2, attempts);
    }

    [Test]
    public void LinkUsesSameDisclosureAndOnlyDisplayedCategoryIsRead()
    {
        var status = new RequestStatusManager();
        var relics = new RelicManager(_master, null, status);
        relics.Apply(new RelicChangesDto { Relics = new[] { new UserRelicDto { RelicId = "R01" } } });
        var manager = new CodexManager(_master, null, new BuffManager(status, new BuffTimer(() => 0)), status, null, relics);
        var state = State();
        state.Entries = state.Entries.Append(new CodexEntryDto
        {
            Category = "synergy",
            ContentId = "S06",
            Status = "discovered"
        }).ToArray();
        manager.Restore(state);
        manager.Open();
        var navigation = new NavigateCodexLinkUseCase(manager);
        var tooltip = navigation.Related("R20").Single();
        Assert.AreEqual("S06", tooltip.Number);
        Assert.AreEqual("영원의 망치질", tooltip.Name);
        StringAssert.Contains("1/3", tooltip.Loadout);
        StringAssert.DoesNotContain("%", tooltip.Detail);
        Assert.IsNull(tooltip.Description);
        var hidden = navigation.Related("S06").Single(c => c.Number == "R16");
        Assert.AreEqual("???", hidden.Name);
        Assert.IsNull(hidden.AssetKey);
        Assert.IsEmpty(navigation.Related("R16"));
        var page = navigation.ExecuteAsync("S06", "R16").GetAwaiter().GetResult();
        Assert.AreEqual(1, page.Index);
        Assert.AreEqual(2, manager.Unread);
        manager.Display(page.Category);
        Assert.AreEqual(1, manager.Unread);
        Assert.AreEqual(3, state.Entries.Length);
        Assert.Throws<InvalidOperationException>(() => manager.Follow("S06", "R02"));
        manager.Close();
    }

    private static CodexStateDto State()
    {
        return new CodexStateDto
        {
            Growth = new CodexGrowthDto { Registered = 2, Target = 55 },
            Entries = new[]
            {
                new CodexEntryDto { Category = "relic", ContentId = "R20", Status = "registered", IsNew = true },
                new CodexEntryDto { Category = "synergy", ContentId = "S01", Status = "registered", IsNew = true }
            }
        };
    }
}
