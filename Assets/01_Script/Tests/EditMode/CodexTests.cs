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

    [Test]
    public void LoreIsVisibleOnlyAfterRegistrationForAllItems()
    {
        string path = Path.Combine(Application.dataPath, "../supabase/migrations/20261223120000_codex_lore.sql");
        string json = File.ReadAllText(path).Split(new[] { "$lore$" }, StringSplitOptions.None)[1];
        var rows = JsonSerializer.Deserialize<JsonElement[]>(json).ToDictionary(row => row.GetProperty("id").GetString());
        CollectionAssert.AreEquivalent(_items.Select(item => item.ContentId), rows.Keys);
        Assert.AreEqual(55, rows.Count);
        var source = JsonSerializer.SerializeToElement(new
        {
            name = "이름",
            grade = "common",
            price = 1,
            lore = "이전 설명",
            effect_text = "효과"
        });
        foreach (var rule in _items)
        {
            var row = rows[rule.ContentId];
            var item = row.Deserialize<CodexItemDto>();
            item.ContentId = rule.ContentId;
            item.Category = rule.Category;
            string hint = row.GetProperty("hint").GetString();
            foreach (var entry in new[] { null, new CodexEntryDto { Status = "discovered" } })
            {
                var hidden = CodexCard.Create(item, entry, source);
                Assert.IsNull(hidden.Description, rule.ContentId);
                Assert.IsNull(hidden.Quote, rule.ContentId);
                Assert.AreEqual(hint, hidden.DetailText(), rule.ContentId);
            }

            var registered = CodexCard.Create(item, new CodexEntryDto { Status = "registered" }, source);
            string text = registered.DetailText();
            StringAssert.Contains(row.GetProperty("description").GetString(), text);
            StringAssert.Contains(row.GetProperty("quote").GetString() + "\n— 헤파이스토스", text);
            StringAssert.Contains(hint, text);
            StringAssert.DoesNotContain("이전 설명", text);
        }
    }

    [Test]
    public void ResizeKeepsBookInsideBlockerAndDismissesLinkHint()
    {
        var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/02_Prefab/Codex/Codex.prefab");
        var root = UnityEngine.Object.Instantiate(prefab);
        try
        {
            var view = root.GetComponent<CodexView>();
            const System.Reflection.BindingFlags Flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            var book = (GameObject)typeof(CodexView).GetField("_book", Flags).GetValue(view);
            book.SetActive(true);
            var surface = (RectTransform)book.transform.GetChild(0);
            var link = book.GetComponentInChildren<CodexLinkView>(true);
            var tip = (Component)typeof(CodexLinkView).GetField("_tooltip", Flags).GetValue(link);
            void Resize(float width, float height)
            {
                ((RectTransform)root.transform).sizeDelta = new Vector2(width, height);
                typeof(CodexView).GetMethod("OnRectTransformDimensionsChange", Flags).Invoke(view, null);
                typeof(CodexView).GetMethod("LateUpdate", Flags).Invoke(view, null);
            }
            link.OnPointerEnter(null);
            Assert.IsTrue(tip.gameObject.activeSelf);
            Resize(1080, 1920);
            Assert.IsFalse(tip.gameObject.activeSelf);
            Assert.LessOrEqual(surface.rect.width * surface.localScale.x, 1080.01f);
            Assert.AreEqual(Vector3.one, book.transform.localScale);
            Resize(1920, 1080);
            Assert.AreEqual(Vector3.one, surface.localScale);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    [Test]
    public void DetailStartsAtTopForNewContentAndKeepsWheelFromTurningPages()
    {
        const System.Reflection.BindingFlags Flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/02_Prefab/Codex/Codex.prefab");
        // 프리팹에는 Canvas가 없고 GameScene의 부모가 제공한다. 화면 크기와 무관하게 월드 좌표로 검사한다.
        var canvas = new GameObject("CodexTest", typeof(Canvas));
        canvas.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
        var root = UnityEngine.Object.Instantiate(prefab, canvas.transform, false);
        try
        {
            var view = root.GetComponent<CodexView>();
            object Get(string name) => typeof(CodexView).GetField(name, Flags).GetValue(view);
            void Set(string name, object value) => typeof(CodexView).GetField(name, Flags).SetValue(view, value);
            object Call(string name, params object[] args) => typeof(CodexView).GetMethod(name, Flags).Invoke(view, args);

            var status = new RequestStatusManager();
            var manager = new CodexManager(DetailMaster(), null, new BuffManager(status, new BuffTimer(() => 0)), status, null);
            var state = State();
            state.Growth.Counts = new Dictionary<string, int>
            {
                { "equipment", 0 }, { "relic", 1 }, { "synergy", 1 }, { "buff", 0 }
            };
            manager.Resume(state);
            var get = new GetCodexViewUseCase(manager);
            Set("_get", get);
            Set("_navigateLink", new NavigateCodexLinkUseCase(manager));
            Set("_effects", null);
            ((GameObject)Get("_book")).SetActive(true);
            var scroll = ((Component)Get("_detail")).GetComponentInParent<UnityEngine.UI.ScrollRect>(true);
            var area = (RectTransform)scroll.transform;
            Vector2 inside = area.TransformPoint(area.rect.center);
            Vector2 list = ((Component)Get("_grid")).transform.position;
            void Read()
            {
                scroll.content.anchoredPosition = new Vector2(0, 40);
                scroll.velocity = new Vector2(0, 500);
            }
            void AssertTop()
            {
                Assert.AreEqual(0, scroll.content.anchoredPosition.y, 0.1f);
                Assert.AreEqual(Vector2.zero, scroll.velocity);
            }
            void Draw(int page) => Call("Render", get.ExecuteAsync("relic", page).GetAwaiter().GetResult());

            Draw(0);
            Assert.IsFalse((bool)Call("IsReadingDetail", inside));
            Call("Select", 1, false);
            Assert.IsTrue((bool)Call("IsReadingDetail", inside));
            Assert.IsFalse((bool)Call("IsReadingDetail", list));
            var ring = (RectTransform)Get("_selection");
            var overview = ((Component)Get("_growth")).gameObject;
            Assert.IsTrue(ring.gameObject.activeSelf);
            Assert.IsFalse(overview.activeSelf);
            Vector3 card = ((UnityEngine.UI.Button[])Get("_cards"))[1].transform.position;
            Assert.Less(Vector3.Distance(card, ring.position), 0.01f);
            CollectionAssert.AreEqual(new[] { false, true, false, false }, ((GameObject[])Get("_tabMarks")).Select(mark => mark.activeSelf));

            Read();
            Call("Select", 2, false);
            AssertTop();
            Read();
            Draw(0);
            Assert.AreEqual(500, scroll.velocity.y);
            Draw(1);
            AssertTop();
            Assert.IsFalse((bool)Call("IsReadingDetail", inside));
            Assert.IsFalse(ring.gameObject.activeSelf);
            Assert.IsTrue(overview.activeSelf);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(canvas);
        }
    }

    // 화면의 성장 현황까지 그리려면 도감 외에 재화와 상점 확률 규칙이 필요하다.
    private MasterDataManager DetailMaster()
    {
        var rows = new[] { ("codex", "codex_config"), ("codex", "codex_items"), ("relic", "relics"), ("synergy", "synergies") }
            .SelectMany(key => _master.Rules.GetAll(key.Item1, key.Item2)).ToList();
        rows.Add(new BalanceRuleDto
        {
            SystemType = CurrencyConfigDto.SystemType,
            ContentId = CurrencyConfigDto.ContentId,
            RuleData = JsonSerializer.SerializeToElement(new { initial_gold = 1000, max_gold = 999999, max_ether = 999 })
        });
        rows.Add(new BalanceRuleDto
        {
            SystemType = "shop",
            ContentId = "shop_probability_table",
            RuleData = JsonSerializer.SerializeToElement(
                new { min_level = 0, max_level = 99, common_weight = 70, rare_weight = 25, legendary_weight = 5 })
        });
        var master = new MasterDataManager(null, null, null);
        typeof(MasterDataManager).GetProperty(nameof(MasterDataManager.Rules))
            .GetSetMethod(true).Invoke(master, new object[] { new BalanceRuleSet("0.1.0", rows) });
        return master;
    }

    [TestCase(null)]
    [TestCase("discovered")]
    public void UnregisteredEquipmentShowsOnlyItsNumberLevelAndHint(string status)
    {
        var item = new CodexItemDto { Category = "equipment", RequiredLevel = 95, DisplayId = "E20", Hint = "힌트" };
        var entry = status == null ? null : new CodexEntryDto { Status = status, IsNew = true };
        var source = JsonSerializer.SerializeToElement(new { name = "엑스칼리버", grade = "mythic" });
        var card = CodexCard.Create(item, entry, source);
        Assert.That(card.PreviewText(), Does.Contain("E20 ???").And.Contain("+95").And.Contain("힌트")
            .And.Not.Contain("엑스칼리버").And.Not.Contain("신화"));
        Assert.IsFalse(card.ShowArtwork);
        Assert.IsFalse(card.IsNew);
    }

    [TestCase(95, "mythic", "신화 · +95~+99")]
    [TestCase(100, "transcendent", "초월 · +100")]
    public void EquipmentRangeStopsBeforeTheNextAppearance(int level, string grade, string expected)
    {
        var items = new[]
        {
            new CodexItemDto { Category = "equipment", RequiredLevel = 100, StartGold = 300 },
            new CodexItemDto { Category = "equipment", RequiredLevel = 95, StartGold = 120 }
        };
        var item = items.Single(row => row.RequiredLevel == level);
        var source = JsonSerializer.SerializeToElement(new { name = "장비", grade });
        var card = CodexCard.Create(item, new CodexEntryDto { Status = "registered" }, source, items);
        StringAssert.Contains($"{expected} · 시작 골드 +{item.StartGold}", card.DetailText());
    }

    [TestCase("common", "일반")]
    [TestCase("rare", "희귀")]
    [TestCase("legendary", "전설")]
    [TestCase("other", "등급 미확인")]
    public void RelicTooltipAndDetailShowKoreanGrade(string grade, string expected)
    {
        var source = JsonSerializer.SerializeToElement(new { name = "이름", grade, price = 8, effect_text = "효과" });
        var item = new CodexItemDto { Category = "relic", ContentId = "R17", DisplayId = "R17", Hint = "힌트" };
        string tooltip = CodexCard.Create(item, new CodexEntryDto { Status = "discovered" }, source).PreviewText();
        string detail = CodexCard.Create(item, new CodexEntryDto { Status = "registered" }, source).DetailText();
        StringAssert.Contains($"\n{expected} · 8 에테르\n효과", tooltip);
        StringAssert.Contains($"\n{expected} · 8 에테르\n효과", detail);
        string hidden = CodexCard.Create(item, null, source).PreviewText();
        StringAssert.DoesNotContain(expected, hidden);
        StringAssert.DoesNotContain("이름", hidden);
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
    public void LateActionSnapshotCannotUndoConfirmedReadingOrHideNewRegistration()
    {
        int saves = 0;
        var repo = new CodexRepository(_ =>
        {
            saves++;
            return UniTask.FromResult(true);
        });
        var status = new RequestStatusManager();
        var manager = new CodexManager(_master, repo, new BuffManager(status, new BuffTimer(() => 0)), status, null);
        manager.Resume(State());
        Assert.IsTrue(manager.Open());
        manager.MarkCover();
        manager.Display("relic");
        manager.Close();
        manager.FlushAsync().GetAwaiter().GetResult();

        var late = State();
        late.LastCategory = "equipment";
        late.Entries = late.Entries.Append(new CodexEntryDto
        {
            Category = "relic",
            ContentId = "R01",
            Status = "registered",
            IsNew = true
        }).ToArray();
        manager.Restore(late);
        Assert.IsTrue(manager.CoverSeen);
        Assert.AreEqual("relic", manager.LastCategory);
        Assert.IsFalse(late.Entries[0].IsNew);
        Assert.IsTrue(late.Entries[1].IsNew);
        Assert.IsTrue(late.Entries[2].IsNew);
        Assert.AreEqual(2, manager.Unread);
        manager.FlushAsync().GetAwaiter().GetResult();
        Assert.AreEqual(1, saves);

        var latest = State();
        latest.LastCategory = "buff";
        manager.Resume(latest);
        Assert.AreEqual("buff", manager.LastCategory);
        Assert.AreEqual(2, manager.Unread);
    }

    [Test]
    public void ReplayedAcknowledgementKeepsLatestBookmarkAndAllowsAnotherVisit()
    {
        var progress = new CodexProgress();
        var state = State();
        progress.Display(state, "relic");
        var first = progress.Capture();
        progress.Confirm(first);
        progress.Display(state, "synergy");
        progress.Confirm(progress.Capture());
        progress.Confirm(first);

        var late = State();
        progress.Overlay(late);
        Assert.AreEqual("synergy", late.LastCategory);
        Assert.IsFalse(late.Entries.Any(entry => entry.IsNew));
        Assert.IsFalse(progress.HasChanges);

        progress.Display(late, "relic");
        progress.Confirm(first);
        var revisit = progress.Capture();
        Assert.AreEqual("relic", revisit.LastCategory);
        CollectionAssert.IsEmpty(revisit.Seen);
        progress.Confirm(revisit);
        progress.Overlay(late);
        Assert.AreEqual("relic", late.LastCategory);
        Assert.IsFalse(progress.HasChanges);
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
    public void PreviewRevealsOnlyPublicCluesBeforeRegistration()
    {
        var item = _items.Single(i => i.ContentId == "S01");
        var source = _master.Rules.GetAll("synergy", "synergies").First().RuleData;
        var hidden = CodexCard.Create(item, null, source);
        StringAssert.Contains("필요 유물 3개", hidden.PreviewText());
        StringAssert.DoesNotContain("티케", hidden.PreviewText());
        Assert.IsFalse(hidden.Discovered);
        Assert.IsFalse(hidden.ShowArtwork);
        var entry = new CodexEntryDto { Status = "discovered" };
        var found = CodexCard.Create(item, entry, source);
        Assert.IsTrue(found.Discovered);
        Assert.IsTrue(found.ShowArtwork);
        StringAssert.Contains("티케", found.PreviewText());
        StringAssert.DoesNotContain("%", found.PreviewText());
        Assert.AreEqual(item.Hint, found.DetailText());

        var relic = CodexCard.Create(_items.Single(i => i.ContentId == "R01"), entry,
            _master.Rules.GetAll("relic", "relics").First().RuleData);
        StringAssert.Contains("4 에테르", relic.PreviewText());
        StringAssert.Contains("효과", relic.PreviewText());
        StringAssert.DoesNotContain("설명", relic.PreviewText());
        Assert.IsNull(relic.AssetKey);
        Assert.IsFalse(relic.ShowArtwork);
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

    [TestCase(false, false)]
    [TestCase(true, false)]
    [TestCase(false, true)]
    public void ExitDuringSaveWaitsForNewBookmarkAndReadIds(bool resume, bool timeout)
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
        manager.RequestContext = () => ("session", "run");
        manager.Resume(State());
        manager.Open();
        manager.Display("relic");
        var periodic = manager.FlushAsync();
        if (resume)
        {
            manager.Resume(State());
        }
        manager.Display("synergy");
        var exit = manager.FlushAsync();
        Assert.AreEqual(UniTaskStatus.Pending, exit.Status);
        Assert.AreEqual(1, sent.Count);
        if (timeout)
        {
            first.TrySetException(new TimeoutException());
        }
        else
        {
            first.TrySetResult(true);
        }
        periodic.GetAwaiter().GetResult();
        exit.GetAwaiter().GetResult();
        Assert.AreEqual(2, sent.Count);
        CollectionAssert.AreEqual(new[] { "R20" }, sent[0].Seen);
        CollectionAssert.AreEqual(timeout ? new[] { "R20", "S01" } : new[] { "S01" }, sent[1].Seen);
        Assert.AreEqual("synergy", sent[1].LastCategory);
        manager.Restore(State());
        Assert.AreEqual(0, manager.Unread);
        Assert.AreEqual("synergy", manager.LastCategory);
        manager.Close();
    }

    [Test]
    public void FailedPlayStateSaveRetainsReadsAndRetriesWithLatestBookmark()
    {
        var status = new RequestStatusManager();
        var saves = new ProgressSaves();
        var buffs = new BuffManager(status, new BuffTimer(() => 0));
        var manager = new CodexManager(_master, CodexRepository.FromPlayState(saves), buffs, status, null);
        manager.Resume(State());
        Assert.IsTrue(manager.Open());
        manager.MarkCover();
        manager.Display("relic");
        manager.FlushAsync().GetAwaiter().GetResult();
        manager.Close();
        Assert.IsFalse(status.IsInputLocked);
        Assert.IsFalse(buffs.IsTimerPaused);

        // 서버에 남아 있던 응답이 와도 실패한 읽음 표시를 되돌리지 않는다.
        manager.Restore(State());
        Assert.AreEqual(1, manager.Unread);
        Assert.IsTrue(manager.CoverSeen);
        Assert.AreEqual("relic", manager.LastCategory);
        Assert.IsTrue(manager.Open());
        manager.Display("synergy");
        manager.Close();
        manager.FlushAsync().GetAwaiter().GetResult();
        manager.FlushAsync().GetAwaiter().GetResult();
        Assert.AreEqual(2, saves.Sent.Count);
        CollectionAssert.AreEqual(new[] { "R20" }, saves.Sent[0].Codex.Seen);
        var retry = saves.Sent[1];
        CollectionAssert.AreEquivalent(new[] { "R20", "S01" }, retry.Codex.Seen);
        Assert.AreEqual("synergy", retry.Codex.LastCategory);
        Assert.IsTrue(retry.Codex.CoverSeen);
        Assert.IsNull(retry.PlayTime);
        Assert.IsNull(retry.BuffTimer);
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

    [TestCase("basic", "success_add", true, "기본 축복 · +99 최종 강화 적용", "횟수를 모두 사용")]
    [TestCase("enhanced", "great_success_add", false, "강화 축복 · +99 최종 강화 미적용", "지속 시간 만료")]
    [TestCase("basic", "break_reduction", true, "기본 축복 · +99 최종 강화 적용", "횟수를 모두 사용")]
    [TestCase("basic", "slip_great_fail_reduction", false, "기본 축복 · +99 최종 강화 미적용", "그 장비를 판매")]
    [TestCase("special", "guaranteed_success", false, "특수 축복 · +99 최종 강화 미적용", "횟수를 모두 사용")]
    [TestCase("enhanced", "great_success_level_add", false, "강화 축복 · +99 최종 강화 미적용", "대성공할 때만")]
    [TestCase("special", "success_level_add", false, "특수 축복 · +99 최종 강화 미적용", "목표 단계 도달")]
    [TestCase("enhanced", "drop_protection", false, "강화 축복 · +99 최종 강화 미적용", "실제로 막을 때만")]
    public void BuffDetailExplainsEffectAndConditionsOnlyAfterRegistration(
        string category, string effect, bool final, string heading, string condition)
    {
        var source = JsonSerializer.SerializeToElement(new
        {
            name = "축복",
            description = "효과 설명",
            category,
            effect_type = effect,
            applies_final = final
        });
        var item = new CodexItemDto { Category = "buff", ContentId = "B01", DisplayId = "B01", Hint = "힌트" };
        string detail = CodexCard.Create(item, new CodexEntryDto { Status = "registered" }, source).DetailText();
        StringAssert.Contains($"{heading}\n효과 설명\n발동 · ", detail);
        StringAssert.Contains(condition, detail);
        StringAssert.DoesNotContain("효과 설명", CodexCard.Create(item, null, source).PreviewText());
    }

    [Test]
    public void GrowthRowsUseRuleLimitsAndUnroundedWeights()
    {
        var config = _master.Rules.Get<CodexConfigDto>("codex", "codex_config");
        var growth = new CodexGrowthDto
        {
            GoldBonus = 4000,
            EtherBonus = 3,
            RareBonus = 0.1m,
            LegendaryBonus = 0.05m,
            BuffBonus = 0.25m,
            FreeRefreshMax = 2
        };
        var currency = new CurrencyConfigDto { InitialGold = 1000, MaxGold = 99999999999, MaxEther = 999 };
        var basis = new ShopProbabilityDto { RareWeight = 40, LegendaryWeight = 30 };
        var rows = CodexGrowthRow.Build(growth, config, _items.Sum(i => i.StartGold), currency, basis);
        CollectionAssert.AreEqual(new decimal[] { 5000, 3, 50, 35, 2, 125 }, rows.Select(r => r.Result));
        CollectionAssert.AreEqual(new[] { 100, 38, 100, 100, 100, 100 }, rows.Select(r => r.Percent));
        CollectionAssert.AreEqual(new[] { false, false, true, true, true, true },
            rows.Select(r => r.Timing.StartsWith("이번 회차 적용", StringComparison.Ordinal)));
        growth.RareBonus = 0.012345m;
        Assert.AreEqual(41.2345m, CodexGrowthRow.Build(growth, config, 1700, currency, basis)[2].Result);
        growth.Counts = new Dictionary<string, int> { { "buff", 3 } };
        Assert.AreEqual(38, new CodexPage { Growth = growth }.CategoryPercent("buff", config));
    }

    [TestCase("", false, "")]
    [TestCase("relic", false, "유물 완성 · 무료 갱신 +1회")]
    [TestCase("relic,synergy", false, "유물 완성 · 무료 갱신 +1회  /  시너지 완성 · 시작 에테르 +2")]
    [TestCase("equipment", true, "장비 완성 · 시작 골드 +300  /  전체 완성 · 시작 골드 +2000 · 무료 갱신 +1회")]
    [TestCase("buff", true, "버프 완성 · 지속 효과 +5%  /  전체 완성 · 시작 골드 +2000 · 무료 갱신 +1회")]
    public void CompletionShowsItsRewardAndFinalMessageOnce(string completed, bool all, string reward)
    {
        var config = _master.Rules.Get<CodexConfigDto>("codex", "codex_config");
        var events = new[]
        {
            new CodexEventDto
            {
                RegisteredIds = new[] { "R20" },
                CompletedCategories = completed.Split(',', StringSplitOptions.RemoveEmptyEntries),
                IsComplete = all
            }
        };
        var history = new CodexEventHistory();
        string text = history.Take(events, config, new CodexGrowthDto()).CompletionText;
        StringAssert.EndsWith(reward, text);
        Assert.AreEqual(all, text.Contains("이제야 이 책의 마지막 장을 채울 수 있겠군.” — 헤파이스토스"));
        Assert.AreEqual(all, text.Contains("\n"));
        Assert.IsNull(history.Take(events, config, new CodexGrowthDto()));
    }

    [TestCase("EQ-002", null)]
    [TestCase("R01", "등록 보상 · 희귀 확률 +0.36%p · 전설 확률 +0.12%p")]
    [TestCase("R20", "등록 보상 · 희귀 확률 +0.73%p · 전설 확률 +0.58%p")]
    [TestCase("S01", "등록 보상 · 시작 에테르 +1개")]
    [TestCase("B01", "등록 보상 · 버프 지속 효과 +2.5%")]
    public void RegistrationRewardUsesRuleValues(string id, string expected)
    {
        var item = _items.Single(i => i.ContentId == id);
        var items = _items.Where(i => i.Category == item.Category).ToArray();
        var config = _master.Rules.Get<CodexConfigDto>("codex", "codex_config");
        Assert.AreEqual(expected, CodexRegistrationReward.Describe(item, items, config));
    }

    [Test]
    public void RegistrationRewardAppearsOnlyOnRegisteredDetail()
    {
        var status = new RequestStatusManager();
        var manager = new CodexManager(_master, null, new BuffManager(status, new BuffTimer(() => 0)), status, null);
        manager.Restore(State());
        var cards = manager.Page("relic", 0).Cards.Concat(manager.Page("relic", 1).Cards).ToArray();
        Assert.IsTrue(cards.Any(card => card.Registered));
        foreach (var card in cards)
        {
            Assert.AreEqual(card.Registered, card.DetailText().Contains("등록 보상 · 희귀 확률"));
            StringAssert.DoesNotContain("등록 보상", card.PreviewText());
        }
    }

    [Test]
    public void DoubleCompletionIsOneUnskippablePresentationAndReplayIsIgnored()
    {
        var status = new RequestStatusManager();
        var buffs = new BuffManager(status, new BuffTimer(() => 0));
        var clock = new BuffTimer(() => 0);
        var manager = new CodexManager(_master, null, buffs, status, clock.Pause);
        manager.Restore(State());
        var finish = new UniTaskCompletionSource();
        var shown = new List<CodexPresentation>();
        var play = new PlayCodexEventsUseCase(manager, p =>
        {
            shown.Add(p);
            return finish.Task;
        });
        var events = JsonSerializer.Deserialize<JsonElement>(@"[
            {""registered_ids"":[""R20""],""completed_categories"":[""relic""]},
            {""registered_ids"":[""S01"",""R20""],""completed_categories"":[""synergy""]}]");
        using (buffs.PauseTimer())
        {
            var first = play.ExecuteAsync(events);
            var replay = play.ExecuteAsync(events);
            Assert.IsTrue(manager.Completing);
            Assert.IsFalse(manager.Open());
            Assert.IsTrue(clock.IsPaused);
            Assert.AreEqual(UniTaskStatus.Pending, first.Status);
            CollectionAssert.AreEqual(new[] { "R20", "S01" }, shown.Single().RegisteredIds);
            CollectionAssert.AreEqual(new[] { "relic", "synergy" }, shown.Single().Categories);
            Assert.AreEqual(3f, shown.Single().Seconds);
            finish.TrySetResult();
            first.GetAwaiter().GetResult();
            replay.GetAwaiter().GetResult();
            Assert.AreEqual(1, shown.Count);
            Assert.IsFalse(manager.Completing);
            Assert.IsFalse(clock.IsPaused);
            Assert.IsTrue(buffs.IsTimerPaused);
        }

        Assert.IsFalse(buffs.IsTimerPaused);
    }

    [TestCase(false)]
    [TestCase(true)]
    public void FinalBookCountsOnlyVisibleSecondsBeforeStory(bool backgroundFrames)
    {
        var status = new RequestStatusManager();
        var buffs = new BuffManager(status, new BuffTimer(() => 0));
        var manager = new CodexManager(_master, null, buffs, status, null);
        manager.Resume(State());
        var end = new UniTaskCompletionSource();
        var shown = new List<CodexPresentation>();
        var play = new PlayCodexEventsUseCase(manager, item =>
        {
            shown.Add(item);
            return end.Task;
        });
        var result = new EnhanceResultDto
        {
            IsCleared = true,
            IsFinal = true,
            LevelAfter = 100,
            CodexEvents = new[]
            {
                new CodexEventDto
                {
                    RegisteredIds = new[] { "EQ-021" },
                    CompletedCategories = new[] { "equipment" },
                    IsComplete = true
                }
            }
        };
        play.AfterEnhanceAsync("final", result).GetAwaiter().GetResult();
        Assert.IsEmpty(shown);
        var sequence = new EndingSequence(EndingSequence.Phase.Detail, true);
        sequence.ReadInput(false, false);
        sequence.ReadInput(false, true);
        var pending = play.AfterDetailAsync("final");
        var item = shown.Single();
        Assert.AreEqual(5f, item.Seconds);
        Assert.IsTrue(item.Complete);
        CollectionAssert.AreEqual(new[] { "equipment" }, item.Categories);
        Assert.AreEqual(0, item.FractionAt(0, true));
        Assert.AreEqual(0.4f, item.FractionAt(2, true));
        item.FractionAt(2, false);
        if (backgroundFrames)
        {
            Assert.AreEqual(0.4f, item.FractionAt(10, false));
        }
        Assert.AreEqual(0.4f, item.FractionAt(12, true));
        sequence.ReadInput(false, true);
        Assert.AreEqual(EndingSequence.Phase.Codex, sequence.Current);
        Assert.IsTrue(status.IsInputLocked);
        Assert.IsTrue(buffs.IsTimerPaused);
        Assert.Less(item.FractionAt(14.99, true), 1);
        Assert.AreEqual(UniTaskStatus.Pending, pending.Status);
        Assert.AreEqual(1, item.FractionAt(15, true));
        end.TrySetResult();
        pending.GetAwaiter().GetResult();
        Assert.IsTrue(sequence.CompleteCodex());
        Assert.AreEqual(EndingSequence.Phase.Story, sequence.Current);
        play.AfterEnhanceAsync("final", result).GetAwaiter().GetResult();
        play.AfterDetailAsync("final").GetAwaiter().GetResult();
        Assert.AreEqual(1, shown.Count);
        Assert.IsFalse(sequence.CompleteCodex());
        Assert.IsFalse(status.IsInputLocked);
        Assert.IsFalse(buffs.IsTimerPaused);
    }

    [TestCase("EQ-002", "청동 단검")]
    [TestCase("EQ-021", "초심")]
    [TestCase("R17", "시험 유물")]
    [TestCase("S01", "시험 시너지")]
    [TestCase("B01", "시험 버프")]
    [TestCase("R18", "새 도감 항목")]
    [TestCase("R19", "새 도감 항목")]
    [TestCase("X99", "새 도감 항목")]
    public void RegistrationBadgeShowsNameInsteadOfId(string id, string expected)
    {
        var rows = _items.Select((item, index) => BadgeRule("codex", "codex_items", index, item)).ToList();
        rows.Add(BadgeRule("equipment", "equipment_definitions", 1, new { equipment_id = "EQ-002", name = "청동 단검" }));
        rows.Add(BadgeRule("equipment", "equipment_definitions", 20, new { equipment_id = "EQ-021", name = "초심" }));
        rows.Add(BadgeRule("relic", "relics", 17, new { relic_id = "R17", name = "시험 유물" }));
        rows.Add(BadgeRule("relic", "relics", 18, new { relic_id = "R18", name = " " }));
        rows.Add(BadgeRule("synergy", "synergies", 1, new { synergy_id = "S01", name = "시험 시너지" }));
        rows.Add(BadgeRule("buff", "buff_definitions", 1, new { buff_id = "B01", name = "시험 버프" }));
        var master = new MasterDataManager(null, null, null);
        typeof(MasterDataManager).GetProperty(nameof(MasterDataManager.Rules))
            .GetSetMethod(true).Invoke(master, new object[] { new BalanceRuleSet("test", rows) });
        var get = new GetCodexViewUseCase(new CodexManager(master, null, null, null, null));

        Assert.AreEqual(expected, get.BadgeName(id));
    }

    private static BalanceRuleDto BadgeRule<T>(string system, string content, int level, T data)
    {
        return new BalanceRuleDto
        {
            SystemType = system,
            ContentId = content,
            RuleLevel = level,
            RuleData = JsonSerializer.SerializeToElement(data)
        };
    }

    [TestCase("finish")]
    [TestCase("cancel")]
    [TestCase("failure")]
    [TestCase("resume")]
    [TestCase("inactive")]
    [TestCase("ordinary")]
    [TestCase("empty")]
    public void FinalRegistrationWaitsOnlyAfterDetailWithoutTakingInput(string outcome)
    {
        var status = new RequestStatusManager();
        var buffs = new BuffManager(status, new BuffTimer(() => 0));
        var manager = new CodexManager(_master, null, buffs, status, null);
        manager.Resume(State());
        var end = new UniTaskCompletionSource();
        int shows = 0;
        var play = new PlayCodexEventsUseCase(manager, item =>
        {
            shows++;
            Assert.IsFalse(item.Blocking);
            Assert.AreEqual(1f, item.Seconds);
            CollectionAssert.AreEqual(new[] { "EQ-021" }, item.RegisteredIds);
            return outcome == "inactive" ? UniTask.CompletedTask : end.Task;
        });
        play.AfterEnhanceAsync("final", new EnhanceResultDto
        {
            IsCleared = outcome != "ordinary",
            CodexEvents = new[] { new CodexEventDto
            {
                RegisteredIds = outcome == "empty" ? Array.Empty<string>() : new[] { "EQ-021" }
            } }
        }).GetAwaiter().GetResult();
        Assert.AreEqual(outcome == "ordinary" ? 1 : 0, shows);
        var pending = play.AfterDetailAsync("final");
        Assert.IsFalse(manager.Completing);
        Assert.IsFalse(status.IsInputLocked);
        Assert.IsFalse(buffs.IsTimerPaused);
        if (outcome == "inactive" || outcome == "ordinary" || outcome == "empty")
        {
            Assert.AreEqual(UniTaskStatus.Succeeded, pending.Status);
            end.TrySetResult();
        }
        else
        {
            Assert.AreEqual(UniTaskStatus.Pending, pending.Status);
            var duplicate = play.AfterDetailAsync("final");
            Assert.AreEqual(UniTaskStatus.Pending, duplicate.Status);
            if (outcome == "resume")
            {
                manager.Resume(State());
                Assert.AreEqual(UniTaskStatus.Succeeded, pending.Status);
            }
            if (outcome == "cancel")
            {
                end.TrySetCanceled();
            }
            else if (outcome == "failure")
            {
                end.TrySetException(new InvalidOperationException());
            }
            else
            {
                end.TrySetResult();
            }
            duplicate.GetAwaiter().GetResult();
        }
        if (outcome == "failure")
        {
            Assert.Throws<InvalidOperationException>(() => pending.GetAwaiter().GetResult());
        }
        else if (outcome == "cancel")
        {
            Assert.Throws<OperationCanceledException>(() => pending.GetAwaiter().GetResult());
        }
        else
        {
            pending.GetAwaiter().GetResult();
        }
        play.AfterDetailAsync("final").GetAwaiter().GetResult();
        Assert.AreEqual(outcome == "empty" ? 0 : 1, shows);
    }

    [TestCase(true)]
    [TestCase(false)]
    public void CompletionReturnsOnceAfterDetailOrDestruction(bool clear)
    {
        var status = new RequestStatusManager();
        var buffs = new BuffManager(status, new BuffTimer(() => 0));
        var manager = new CodexManager(_master, null, buffs, status, null);
        manager.Resume(State());
        var end = new UniTaskCompletionSource();
        int shows = 0;
        var play = new PlayCodexEventsUseCase(manager, item =>
        {
            shows++;
            Assert.IsTrue(status.IsInputLocked);
            Assert.AreEqual(clear ? 5f : 3f, item.Seconds);
            return end.Task;
        });
        var events = new[] { new CodexEventDto { CompletedCategories = new[] { "equipment" }, IsComplete = clear } };
        var result = new EnhanceResultDto { IsFinal = true, IsCleared = clear, IsDestroyed = !clear, CodexEvents = events };
        var pending = play.AfterEnhanceAsync("run", result);
        if (clear)
        {
            pending.GetAwaiter().GetResult();
            play.AfterDetailAsync("other").GetAwaiter().GetResult();
            Assert.AreEqual(0, shows);
            pending = play.AfterDetailAsync("run");
        }
        Assert.AreEqual(1, shows);
        Assert.AreEqual(UniTaskStatus.Pending, pending.Status);
        var duplicate = clear ? play.AfterDetailAsync("run") : play.AfterEnhanceAsync("run", result);
        Assert.AreEqual(UniTaskStatus.Pending, duplicate.Status);
        end.TrySetResult();
        pending.GetAwaiter().GetResult();
        duplicate.GetAwaiter().GetResult();
        play.ExecuteAsync(JsonSerializer.SerializeToElement(events)).GetAwaiter().GetResult();
        Assert.AreEqual(1, shows);
        Assert.IsFalse(status.IsInputLocked);
        Assert.IsFalse(buffs.IsTimerPaused);
    }

    [Test]
    public void DestructionFinishingAfterRunChangeCannotConsumeNewCompletion()
    {
        var status = new RequestStatusManager();
        var manager = new CodexManager(_master, null, new BuffManager(status, new BuffTimer(() => 0)), status, null);
        string run = "old";
        manager.RequestContext = () => ("session", run);
        manager.Resume(State());
        int shows = 0;
        var play = new PlayCodexEventsUseCase(manager, _ =>
        {
            shows++;
            return UniTask.CompletedTask;
        });
        var result = new EnhanceResultDto
        {
            IsDestroyed = true,
            CodexEvents = new[] { new CodexEventDto { CompletedCategories = new[] { "buff" } } }
        };
        run = "new";
        manager.Resume(State());
        play.AfterEnhanceAsync("old", result).GetAwaiter().GetResult();
        Assert.AreEqual(0, shows);
        play.AfterEnhanceAsync("new", result).GetAwaiter().GetResult();
        Assert.AreEqual(1, shows);
        Assert.IsFalse(status.IsInputLocked);
    }

    [TestCase("session", null, 1)]
    [TestCase(null, null, 0)]
    [TestCase("other", null, 0)]
    [TestCase("session", "next", 0)]
    public void DetailAllowsRunExitButNotAChangedOwner(string session, string run, int expected)
    {
        var status = new RequestStatusManager();
        var manager = new CodexManager(_master, null, new BuffManager(status, new BuffTimer(() => 0)), status, null);
        var context = ("session", "run");
        manager.RequestContext = () => context;
        manager.Resume(State());
        int shows = 0;
        var play = new PlayCodexEventsUseCase(manager, _ =>
        {
            shows++;
            return UniTask.CompletedTask;
        });
        play.AfterEnhanceAsync("run", new EnhanceResultDto
        {
            IsCleared = true,
            CodexEvents = new[] { new CodexEventDto { IsComplete = true } }
        }).GetAwaiter().GetResult();
        context = (session, run);
        play.AfterDetailAsync("run").GetAwaiter().GetResult();
        Assert.AreEqual(expected, shows);
        Assert.IsFalse(status.IsInputLocked);
    }

    [Test]
    public void QueuedShopCompletionDropsOnLogoutBeforeNextSnapshot()
    {
        var status = new RequestStatusManager();
        var manager = new CodexManager(_master, null, new BuffManager(status, new BuffTimer(() => 0)), status, null);
        string session = "first";
        manager.RequestContext = () => (session, "run");
        manager.Resume(State());
        var finish = new UniTaskCompletionSource();
        int count = 0;
        var play = new PlayCodexEventsUseCase(manager, _ => ++count == 1 ? finish.Task : UniTask.CompletedTask);
        var first = play.ExecuteAsync(JsonSerializer.Deserialize<JsonElement>(@"[{""completed_categories"":[""relic""]}]"));
        var queued = play.ExecuteAsync(JsonSerializer.Deserialize<JsonElement>(@"[{""completed_categories"":[""buff""]}]"));
        session = null;
        finish.TrySetResult();
        first.GetAwaiter().GetResult();
        queued.GetAwaiter().GetResult();
        play.ExecuteAsync(JsonSerializer.Deserialize<JsonElement>(@"[{""completed_categories"":[""equipment""]}]"))
            .GetAwaiter().GetResult();
        Assert.AreEqual(1, count);
        Assert.IsFalse(status.IsInputLocked);
    }

    [Test]
    public void ResumeDropsPendingDetailAndReplacesPreviousAccountHistory()
    {
        var status = new RequestStatusManager();
        var manager = new CodexManager(_master, null, new BuffManager(status, new BuffTimer(() => 0)), status, null);
        var previous = State();
        previous.Growth.IsComplete = true;
        manager.Resume(previous);
        int shows = 0;
        var play = new PlayCodexEventsUseCase(manager, item =>
        {
            shows++;
            return UniTask.CompletedTask;
        });
        var events = new[] { new CodexEventDto { IsComplete = true } };
        play.AfterEnhanceAsync("old", new EnhanceResultDto { IsCleared = true, CodexEvents = events }).GetAwaiter().GetResult();
        manager.Resume(State());
        play.AfterDetailAsync("old").GetAwaiter().GetResult();
        Assert.AreEqual(0, shows);
        play.ExecuteAsync(JsonSerializer.SerializeToElement(events)).GetAwaiter().GetResult();
        Assert.AreEqual(1, shows);
    }

    [Test]
    public void RegistrationDoesNotBlockAndResumeDoesNotReplay()
    {
        var status = new RequestStatusManager();
        var buffs = new BuffManager(status, new BuffTimer(() => 0));
        var manager = new CodexManager(_master, null, buffs, status, null);
        var state = State();
        state.Growth.CompletedCategories = new[] { "synergy" };
        manager.Resume(state);
        var finish = new UniTaskCompletionSource();
        var shown = new List<CodexPresentation>();
        var play = new PlayCodexEventsUseCase(manager, p =>
        {
            shown.Add(p);
            return finish.Task;
        });
        play.ExecuteAsync(JsonSerializer.Deserialize<JsonElement>(
            @"[{""registered_ids"":[""S01""],""completed_categories"":[""synergy""]}]")).GetAwaiter().GetResult();
        Assert.IsEmpty(shown);
        var task = play.ExecuteAsync(JsonSerializer.Deserialize<JsonElement>(@"[{""registered_ids"":[""B02""]}]"));
        Assert.AreEqual(UniTaskStatus.Succeeded, task.Status);
        task.GetAwaiter().GetResult();
        Assert.AreEqual(1f, shown.Single().Seconds);
        Assert.IsFalse(status.IsInputLocked);
        Assert.IsFalse(buffs.IsTimerPaused);
        finish.TrySetResult();
    }

    [Test]
    public void AllCompletionIncludesCategoriesAndReleasesTimersOnInterruption()
    {
        var status = new RequestStatusManager();
        var buffs = new BuffManager(status, new BuffTimer(() => 0));
        var manager = new CodexManager(_master, null, buffs, status, null);
        manager.Restore(State());
        var events = JsonSerializer.Deserialize<JsonElement>(
            @"[{""completed_categories"":[""relic"",""synergy""],""is_complete"":true}]");
        int count = 0;
        var play = new PlayCodexEventsUseCase(manager, p =>
        {
            count++;
            Assert.AreEqual(5f, p.Seconds);
            Assert.IsTrue(status.IsInputLocked);
            Assert.AreEqual(2, p.Categories.Length);
            Assert.IsTrue(buffs.IsTimerPaused);
            return UniTask.FromException(new InvalidOperationException());
        });
        Assert.Throws<InvalidOperationException>(() => play.ExecuteAsync(events).GetAwaiter().GetResult());
        play.ExecuteAsync(events).GetAwaiter().GetResult();
        Assert.AreEqual(1, count);
        Assert.IsFalse(manager.Completing);
        Assert.IsFalse(status.IsInputLocked);
        Assert.IsFalse(buffs.IsTimerPaused);
    }

    [Test]
    public void CompleteCoverVisualFollowsRestoredCategoriesWithoutOpeningBook()
    {
        var root = new GameObject("Codex cover");
        root.SetActive(false);
        try
        {
            var status = new RequestStatusManager();
            var manager = new CodexManager(_master, null, new BuffManager(status, new BuffTimer(() => 0)), status, null);
            var view = root.AddComponent<CodexView>();
            var cover = new GameObject("Gold");
            cover.transform.SetParent(root.transform);
            string[] categories = { "equipment", "relic", "synergy", "buff" };
            var seals = categories.Select(key => new GameObject(key)).ToArray();
            foreach (var seal in seals)
            {
                seal.transform.SetParent(root.transform);
            }

            const System.Reflection.BindingFlags Fields = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            void Set(string name, object value) => typeof(CodexView).GetField(name, Fields).SetValue(view, value);
            var label = new GameObject("Unread", typeof(RectTransform));
            label.transform.SetParent(root.transform);
            var textType = typeof(CodexView).GetField("_unread", Fields).FieldType.Assembly.GetType("TMPro.TextMeshProUGUI", true);
            Set("_unread", label.AddComponent(textType));
            Set("_get", new GetCodexViewUseCase(manager));
            Set("_goldCover", cover);
            Set("_book", root);
            Set("_seals", seals);
            var state = State();
            foreach (bool complete in new[] { false, true, false })
            {
                state.Growth.IsComplete = complete;
                state.Growth.CompletedCategories = complete ? categories : new[] { "synergy" };
                manager.Resume(state);
                view.UpdateHighestLevel(0);
                Assert.AreEqual(complete, cover.activeSelf);
                for (int i = 0; i < seals.Length; i++)
                {
                    Assert.AreEqual(complete || i == 2, seals[i].activeSelf);
                }
                Assert.IsFalse(manager.IsOpen);
                Assert.IsFalse(status.IsInputLocked);
            }
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    [Test]
    public void PageEdgesClampWithoutReadingTheOtherCategory()
    {
        var status = new RequestStatusManager();
        var manager = new CodexManager(_master, null, new BuffManager(status, new BuffTimer(() => 0)), status, null);
        manager.Resume(State());
        var get = new GetCodexViewUseCase(manager);
        Assert.IsTrue(manager.Open());
        var first = get.ExecuteAsync("relic", -1).GetAwaiter().GetResult();
        var last = get.ExecuteAsync("relic", 2).GetAwaiter().GetResult();
        Assert.AreEqual(0, first.Index);
        Assert.AreEqual(1, last.Index);
        Assert.AreEqual("R12", first.Cards.Last().ContentId);
        Assert.AreEqual("R13", last.Cards.First().ContentId);
        Assert.AreEqual("R20", last.Cards.Last().ContentId);
        Assert.AreEqual(2, get.Unread);
        new EnterCodexCategoryUseCase(manager).Display("relic");
        var previous = get.ExecuteAsync("relic", last.Index - 1).GetAwaiter().GetResult();
        Assert.AreEqual(1, previous.Unread["synergy"]);
        Assert.AreEqual(1, get.Unread);
        manager.Close();
    }

    [Test]
    public void DiscoveryRespectsArtworkAndResumeNeverReplays()
    {
        var status = new RequestStatusManager();
        var manager = new CodexManager(_master, null, new BuffManager(status, new BuffTimer(() => 0)), status, null);
        manager.Resume(State());
        var next = State();
        var relic = new CodexEntryDto { Category = "relic", ContentId = "R02", Status = "discovered" };
        var synergy = new CodexEntryDto { Category = "synergy", ContentId = "S02", Status = "discovered" };
        next.Entries = next.Entries.Append(relic).Append(synergy).ToArray();
        manager.Restore(next);
        var get = new GetCodexViewUseCase(manager);
        Assert.IsFalse(get.TakeReveal("S02"));
        Assert.IsTrue(manager.Open());
        Assert.IsFalse(get.TakeReveal("R02"));
        Assert.IsFalse(get.TakeReveal("S01"));
        Assert.IsTrue(get.TakeReveal("S02"));
        relic.Status = "registered";
        synergy.Status = "registered";
        manager.Restore(next);
        Assert.IsFalse(get.TakeReveal("S02"));
        Assert.IsTrue(get.TakeReveal("R02"));
        manager.Restore(next);
        Assert.IsFalse(get.TakeReveal("R02"));
        manager.Close();
        manager.Resume(next);
        Assert.IsTrue(manager.Open());
        Assert.IsFalse(get.TakeReveal("R02"));
        Assert.IsFalse(get.TakeReveal("S02"));
        manager.Close();
    }

    [TestCase(0f, 0, 7)]
    [TestCase(0.25f, 4, 3)]
    [TestCase(0.4375f, 7, 0)]
    [TestCase(0.5f, 7, 0)]
    public void BookStopsOnLastFrameInBothDirections(float t, int opening, int closing)
    {
        Assert.AreEqual(opening, CodexPageEffectsView.BookFrame(t, false));
        Assert.AreEqual(closing, CodexPageEffectsView.BookFrame(t, true));
    }

    [Test]
    public void RepeatedTurnsReusePageAndRestoreOriginalPose()
    {
        var root = new GameObject("Codex test");
        try
        {
            var sheet = new GameObject("Sheet", typeof(RectTransform)).GetComponent<RectTransform>();
            var seal = new GameObject("Seal", typeof(RectTransform)).GetComponent<RectTransform>();
            sheet.SetParent(root.transform);
            seal.SetParent(root.transform);
            var scale = new Vector3(1.2f, 0.8f, 1);
            var rotation = Quaternion.Euler(0, 0, 12);
            sheet.localScale = scale;
            sheet.localRotation = rotation;
            seal.localScale = scale;
            var effects = root.AddComponent<CodexPageEffectsView>();
            const System.Reflection.BindingFlags Fields = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            typeof(CodexPageEffectsView).GetField("_sheet", Fields).SetValue(effects, sheet);
            typeof(CodexPageEffectsView).GetField("_seals", Fields).SetValue(effects, new[] { seal });
            for (int i = 0; i < 100; i++)
            {
                effects.Turn(1, 0);
                Assert.Less(sheet.localScale.x, scale.x);
                effects.Turn(-1, 0);
                effects.Stop();
                effects.Stop();
                Assert.AreEqual(scale, sheet.localScale);
                Assert.AreEqual(scale, seal.localScale);
                Assert.Less(Quaternion.Angle(rotation, sheet.localRotation), 0.1f);
            }

            Assert.AreEqual(2, root.transform.childCount);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    [Test]
    public void OpeningFailureAndRepeatedCloseReleaseOnlyOwnedPauses()
    {
        var status = new RequestStatusManager();
        var buffs = new BuffManager(status, new BuffTimer(() => 0));
        var clock = new BuffTimer(() => 0);
        var manager = new CodexManager(_master, null, buffs, status, clock.Pause);
        manager.Restore(State());
        bool fail = true;
        int closeCount = 0;
        manager.OpenChanged += open =>
        {
            if (open && fail)
            {
                throw new InvalidOperationException();
            }

            if (!open)
            {
                closeCount++;
            }
        };
        Assert.Throws<InvalidOperationException>(() => manager.Open());
        Assert.IsFalse(status.IsInputLocked);
        Assert.IsFalse(manager.IsOpen);
        Assert.IsFalse(clock.IsPaused);
        Assert.IsFalse(buffs.IsTimerPaused);
        fail = false;
        using (buffs.PauseTimer())
        {
            for (int i = 0; i < 100; i++)
            {
                Assert.IsTrue(manager.Open());
                Assert.IsTrue(clock.IsPaused);
                manager.Close();
                manager.Close();
                Assert.IsFalse(clock.IsPaused);
                Assert.IsTrue(buffs.IsTimerPaused);
            }
        }

        Assert.AreEqual(101, closeCount);
        Assert.IsFalse(buffs.IsTimerPaused);
    }

    [Test]
    public void ResumePublishesHistoryBeforeListenersCanReplayCompletion()
    {
        var status = new RequestStatusManager();
        var buffs = new BuffManager(status, new BuffTimer(() => 0));
        var manager = new CodexManager(_master, null, buffs, status, null);
        var state = State();
        state.Growth.CompletedCategories = new[] { "synergy" };
        var events = new[] { new CodexEventDto { CompletedCategories = new[] { "synergy" } } };
        int shown = 0;
        int changes = 0;
        manager.Changed += () =>
        {
            changes++;
            manager.PlayAsync(events, _ =>
            {
                shown++;
                return UniTask.CompletedTask;
            }).GetAwaiter().GetResult();
        };
        manager.Resume(state);
        Assert.AreEqual(1, changes);
        Assert.AreEqual(0, shown);
        Assert.IsFalse(status.IsInputLocked);
    }

    [Test]
    public void ResumeDropsQueuedCompletionWithoutConsumingLaterEventOrOtherLock()
    {
        var status = new RequestStatusManager();
        var buffs = new BuffManager(status, new BuffTimer(() => 0));
        var manager = new CodexManager(_master, null, buffs, status, null);
        manager.Restore(State());
        var first = new UniTaskCompletionSource();
        var active = manager.PlayAsync(new[] { new CodexEventDto { CompletedCategories = new[] { "relic" } } },
            _ => first.Task);
        var events = new[] { new CodexEventDto { CompletedCategories = new[] { "equipment" } } };
        int shown = 0;
        UniTask Show(CodexPresentation item)
        {
            shown++;
            Assert.IsTrue(status.IsInputLocked);
            return UniTask.CompletedTask;
        }

        var queued = manager.PlayAsync(events, Show);
        using (status.LockInput())
        {
            manager.Resume(State());
            Assert.IsFalse(manager.Completing);
            Assert.IsFalse(buffs.IsTimerPaused);
            Assert.AreEqual(UniTaskStatus.Succeeded, active.Status);
            Assert.AreEqual(UniTaskStatus.Succeeded, queued.Status);
            first.TrySetResult();
            active.GetAwaiter().GetResult();
            queued.GetAwaiter().GetResult();
            Assert.AreEqual(0, shown);
            Assert.IsFalse(manager.Completing);
            Assert.IsTrue(status.IsInputLocked);
        }

        manager.PlayAsync(events, Show).GetAwaiter().GetResult();
        manager.PlayAsync(events, Show).GetAwaiter().GetResult();
        Assert.AreEqual(1, shown);
        Assert.IsFalse(status.IsInputLocked);
        Assert.IsFalse(buffs.IsTimerPaused);
    }

    [Test]
    public void RestoredFinalDetailDoesNotWaitForOldShopOrLoseItsLockToLateCallback()
    {
        var status = new RequestStatusManager();
        var buffs = new BuffManager(status, new BuffTimer(() => 0));
        var manager = new CodexManager(_master, null, buffs, status, null);
        string run = "old";
        manager.RequestContext = () => ("account", run);
        manager.Resume(State());
        var previous = new UniTaskCompletionSource();
        var finish = new UniTaskCompletionSource();
        var shown = new List<CodexPresentation>();
        var play = new PlayCodexEventsUseCase(manager, item =>
        {
            shown.Add(item);
            return item.Complete ? finish.Task : previous.Task;
        });
        var old = play.ExecuteAsync(JsonSerializer.SerializeToElement(new[]
        {
            new CodexEventDto { CompletedCategories = new[] { "relic" } }
        }));
        run = "final";
        manager.Resume(State());
        play.AfterEnhanceAsync(run, new EnhanceResultDto
        {
            IsFinal = true,
            IsCleared = true,
            CodexEvents = new[]
            {
                new CodexEventDto { CompletedCategories = new[] { "equipment" } },
                new CodexEventDto { CompletedCategories = new[] { "buff" }, IsComplete = true }
            }
        }).GetAwaiter().GetResult();
        Assert.AreEqual(1, shown.Count);
        run = null;
        var detail = play.AfterDetailAsync("final");
        Assert.AreEqual(2, shown.Count);
        Assert.AreEqual(5f, shown.Last().Seconds);
        CollectionAssert.AreEqual(new[] { "equipment", "buff" }, shown.Last().Categories);
        previous.TrySetResult();
        old.GetAwaiter().GetResult();
        Assert.IsTrue(manager.Completing);
        Assert.IsTrue(status.IsInputLocked);
        Assert.IsTrue(buffs.IsTimerPaused);
        finish.TrySetResult();
        detail.GetAwaiter().GetResult();
        play.AfterDetailAsync("final").GetAwaiter().GetResult();
        Assert.AreEqual(2, shown.Count);
        Assert.IsFalse(status.IsInputLocked);
        Assert.IsFalse(buffs.IsTimerPaused);
    }

    [Test]
    public void QueuedCompletionsKeepTimePausedAcrossHandoff()
    {
        var status = new RequestStatusManager();
        var buffs = new BuffManager(status, new BuffTimer(() => 0));
        var clock = new BuffTimer(() => 0);
        var manager = new CodexManager(_master, null, buffs, status, clock.Pause);
        manager.Restore(State());
        var first = new UniTaskCompletionSource();
        var second = new UniTaskCompletionSource();
        var shown = new List<string>();
        UniTask Show(CodexPresentation item)
        {
            shown.Add(item.Categories.Single());
            return shown.Count == 1 ? first.Task : second.Task;
        }

        var purchase = manager.PlayAsync(new[] { new CodexEventDto { CompletedCategories = new[] { "relic" } } }, Show);
        var ending = manager.PlayAsync(new[] { new CodexEventDto { CompletedCategories = new[] { "equipment" }, IsComplete = true } }, Show);
        Assert.AreEqual(1, shown.Count);
        first.TrySetResult();
        purchase.GetAwaiter().GetResult();
        CollectionAssert.AreEqual(new[] { "relic", "equipment" }, shown);
        Assert.IsTrue(clock.IsPaused);
        Assert.IsTrue(buffs.IsTimerPaused);
        Assert.IsTrue(manager.Completing);
        second.TrySetResult();
        ending.GetAwaiter().GetResult();
        Assert.IsFalse(clock.IsPaused);
        Assert.IsFalse(buffs.IsTimerPaused);
        Assert.IsFalse(manager.Completing);
    }

    [TestCase(false, 1000, 4000)]
    [TestCase(true, 3000, 5000)]
    public void DestructionBuffOnlyPausesForCompletion(bool completes, int duration, int remaining)
    {
        double now = 0;
        var status = new RequestStatusManager();
        var buffs = new BuffManager(status, new BuffTimer(() => now));
        buffs.ApplyStateChanges(JsonSerializer.SerializeToElement(new
        {
            buffs = new[] { new { source_id = "B02", instance_id = Guid.NewGuid(), duration_ms = 5000, remaining_ms = 5000 } }
        }));
        var manager = new CodexManager(_master, null, buffs, status, null);
        manager.Restore(State());
        var finish = new UniTaskCompletionSource();
        CodexPresentation shown = null;
        var play = new PlayCodexEventsUseCase(manager, item =>
        {
            shown = item;
            return finish.Task;
        });
        var events = new[]
        {
            new CodexEventDto { RegisteredIds = new[] { "B01" } },
            new CodexEventDto
            {
                RegisteredIds = new[] { "B02" },
                CompletedCategories = completes ? new[] { "buff" } : Array.Empty<string>()
            }
        };
        var pending = play.ExecuteAsync(JsonSerializer.SerializeToElement(events));
        CollectionAssert.AreEqual(new[] { "B01", "B02" }, shown.RegisteredIds);
        Assert.AreEqual(duration, shown.Seconds * 1000);
        Assert.AreEqual(completes, status.IsInputLocked);
        now += duration;
        Assert.AreEqual(remaining, buffs.RemainingMs);
        finish.TrySetResult();
        pending.GetAwaiter().GetResult();
        now += 250;
        Assert.AreEqual(remaining - 250, buffs.RemainingMs);
        Assert.IsFalse(status.IsInputLocked);
    }

    [TestCase("B01", 10, 13)]
    [TestCase("B03", 5, 6)]
    [TestCase("B05", 2, 3)]
    [TestCase("B06", 4, 5)]
    [TestCase("B08", 8, 10)]
    public void GrowthRoundsUsesWithoutChangingBaseRules(string id, int uses, int expected)
    {
        var level = new CodexBuffLevelDto { BuffId = id, Uses = uses, EffectValue = 0.2m };
        var preview = level.ForGrowth(0.25m);
        Assert.AreEqual(expected, preview.Uses);
        Assert.AreEqual(0.2m, preview.EffectValue);
        Assert.AreEqual(uses, level.Uses);
        Assert.AreEqual(uses, level.ForGrowth(0).Uses);
    }

    [Test]
    public void BuffPageUsesOneGrowthSnapshotAndPreservesAcquiredLevels()
    {
        var rules = _master.Rules.GetAll("codex", "codex_config")
            .Concat(_master.Rules.GetAll("codex", "codex_items")).ToList();
        var entries = new List<CodexEntryDto>();
        for (int i = 1; i <= 8; i++)
        {
            string id = $"B{i:00}";
            entries.Add(new CodexEntryDto
            {
                Category = "buff",
                ContentId = id,
                Status = "registered",
                AcquiredLevels = new[] { 5 },
                HighestLevel = 5
            });
            rules.Add(new BalanceRuleDto
            {
                SystemType = "buff",
                ContentId = "buff_definitions",
                RuleLevel = i,
                RuleData = JsonSerializer.SerializeToElement(new { buff_id = id, name = id })
            });
            var level = new CodexBuffLevelDto { BuffId = id, Level = 5 };
            switch (id)
            {
                case "B02":
                    level.DurationMs = 15000;
                    break;
                case "B04":
                    level.EffectValue = 0.70m;
                    break;
                case "B07":
                    level.EffectValue = 3;
                    break;
                default:
                    level.Uses = 5;
                    break;
            }

            rules.Add(new BalanceRuleDto
            {
                SystemType = "buff",
                ContentId = "buff_levels",
                RuleLevel = i * 10 + 5,
                RuleData = JsonSerializer.SerializeToElement(level)
            });
        }

        var master = new MasterDataManager(null, null, null);
        typeof(MasterDataManager).GetProperty(nameof(MasterDataManager.Rules))
            .SetValue(master, new BalanceRuleSet("0.1.0", rules));
        var status = new RequestStatusManager();
        var manager = new CodexManager(master, null, new BuffManager(status, new BuffTimer(() => 0)), status, null);
        var state = new CodexStateDto
        {
            Entries = entries.ToArray(),
            Growth = new CodexGrowthDto { Registered = 8, Target = 55, BuffBonus = 0.25m }
        };
        manager.Resume(state);
        var page = manager.Page("buff", 0);
        Assert.IsTrue(page.AllBuffLevels);
        Assert.AreEqual(8, page.Growth.Registered);
        Assert.AreEqual(15, page.Percent);
        foreach (var card in page.Cards)
        {
            CollectionAssert.AreEqual(new[] { 5 }, card.Levels);
            Assert.AreEqual(5, card.Highest);
            var level = card.BuffLevels.Single();
            switch (card.ContentId)
            {
                case "B02":
                    Assert.AreEqual(18750, level.DurationMs);
                    break;
                case "B04":
                    Assert.AreEqual(0.70m, level.EffectValue);
                    break;
                case "B07":
                    Assert.AreEqual(3m, level.EffectValue);
                    break;
                default:
                    Assert.AreEqual(6, level.Uses);
                    break;
            }
        }

        Assert.AreEqual(18750, manager.Page("buff", 0).Cards[1].BuffLevels.Single().DurationMs);
        Assert.AreEqual(0.25m, manager.Growth.BuffBonus);
    }

    [TestCase(true)]
    [TestCase(false)]
    public void FirstCoverDefersCategoryReadsUntilVisibleTimeElapses(bool hiddenFrames)
    {
        var status = new RequestStatusManager();
        var buffs = new BuffManager(status, new BuffTimer(() => 0));
        var manager = new CodexManager(_master, null, buffs, status, null);
        var open = new OpenCodexUseCase(manager);
        manager.Resume(State());
        Assert.IsTrue(open.ExecuteAsync().GetAwaiter().GetResult());
        open.MarkCover();
        Assert.IsFalse(open.AdvanceCover(0, true));
        Assert.IsFalse(open.AdvanceCover(0.5, true));
        open.SyncPause(true, false);
        if (hiddenFrames)
        {
            Assert.IsFalse(open.AdvanceCover(5, false));
            Assert.IsFalse(open.AdvanceCover(10, true));
        }
        Assert.IsTrue(open.CoverSeen);
        Assert.AreEqual(2, manager.Unread);
        open.SyncPause(false, true);
        Assert.IsFalse(open.AdvanceCover(12, true));
        Assert.IsFalse(open.AdvanceCover(12.99, true));
        Assert.IsTrue(open.AdvanceCover(13, true));
        manager.Display("relic");
        Assert.AreEqual(1, manager.Unread);
        Assert.IsFalse(open.AdvanceCover(14, true));
        open.Close();
    }

    [TestCase("relic")]
    [TestCase("synergy")]
    public void ResumeDuringCoverKeepsNewAccountUnreadUntilReopened(string bookmark)
    {
        var root = new GameObject("Codex session");
        root.SetActive(false);
        try
        {
            var status = new RequestStatusManager();
            var buffs = new BuffManager(status, new BuffTimer(() => 0));
            var manager = new CodexManager(_master, null, buffs, status, null);
            string account = "first";
            manager.RequestContext = () => (account, "run");
            manager.Resume(State());
            var open = new OpenCodexUseCase(manager);
            var view = root.AddComponent<CodexView>();
            var binder = root.AddComponent<CodexBinder>();
            const System.Reflection.BindingFlags Fields = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            typeof(CodexView).GetField("_open", Fields).SetValue(view, open);
            typeof(CodexBinder).GetField("_book", Fields).SetValue(binder, view);
            var resume = typeof(CodexBinder).GetMethod("OnResumed", Fields);
            manager.Resumed += () => resume.Invoke(binder, null);
            var session = typeof(CodexView).GetField("_session", Fields);
            var previous = session.GetValue(view);
            Assert.IsTrue(open.ExecuteAsync().GetAwaiter().GetResult());
            open.MarkCover();
            Assert.IsFalse(open.AdvanceCover(0, true));
            Assert.IsFalse(open.AdvanceCover(0.5, true));

            account = "second";
            var next = State();
            next.LastCategory = bookmark;
            manager.Resume(next);
            Assert.AreNotEqual(previous, session.GetValue(view));
            Assert.IsFalse(open.IsOpen);
            Assert.IsFalse(status.IsInputLocked);
            Assert.IsFalse(open.CoverSeen);
            Assert.AreEqual(2, manager.Unread);

            Assert.IsTrue(open.ExecuteAsync().GetAwaiter().GetResult());
            open.MarkCover();
            Assert.IsFalse(open.AdvanceCover(2, true));
            Assert.IsTrue(open.AdvanceCover(3.5, true));
            manager.Display(open.LastCategory);
            Assert.AreEqual(1, manager.Unread);
            Assert.IsTrue(next.Entries.Single(entry => entry.Category != bookmark).IsNew);
            open.Close();
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    [Test]
    public void ReopeningRestoresCoverBookmarkAndOnlyUnconfirmedReads()
    {
        var status = new RequestStatusManager();
        var sent = new List<CodexProgressDto>();
        var saves = new CodexRepository(delta =>
        {
            sent.Add(delta);
            return UniTask.FromResult(sent.Count > 1);
        });
        var manager = new CodexManager(_master, saves, new BuffManager(status, new BuffTimer(() => 0)), status, null);
        var open = new OpenCodexUseCase(manager);
        var enter = new EnterCodexCategoryUseCase(manager);
        manager.Resume(State());
        Assert.IsTrue(open.ExecuteAsync().GetAwaiter().GetResult());
        Assert.AreEqual(1.5f, open.CoverSeconds);
        Assert.IsFalse(open.CoverSeen);
        open.MarkCover();
        enter.Display("relic");
        open.Close();
        enter.FlushAsync().GetAwaiter().GetResult();
        manager.Resume(State());
        Assert.IsTrue(open.ExecuteAsync().GetAwaiter().GetResult());
        Assert.IsTrue(open.CoverSeen);
        Assert.AreEqual("relic", open.LastCategory);
        Assert.AreEqual(1, manager.Unread);
        open.Close();
        enter.FlushAsync().GetAwaiter().GetResult();
        enter.FlushAsync().GetAwaiter().GetResult();
        Assert.AreEqual(2, sent.Count);
        Assert.IsTrue(sent[1].CoverSeen);
        Assert.AreEqual("relic", sent[1].LastCategory);
        CollectionAssert.AreEqual(new[] { "R20" }, sent[1].Seen);
    }

    [TestCase(true)]
    [TestCase(false)]
    public void SameManagerSeparatesPendingReadsAcrossSessions(bool oldSuccess)
    {
        var status = new RequestStatusManager();
        var first = new UniTaskCompletionSource<bool>();
        var second = new UniTaskCompletionSource<bool>();
        var sent = new List<CodexProgressDto>();
        var repository = new CodexRepository(delta =>
        {
            sent.Add(delta);
            return sent.Count == 1 ? first.Task : second.Task;
        });
        var manager = new CodexManager(_master, repository, new BuffManager(status, new BuffTimer(() => 0)), status, null);
        string session = "first";
        manager.RequestContext = () => (session, "run");
        manager.Resume(State());
        Assert.IsTrue(manager.Open());
        manager.MarkCover();
        manager.Display("relic");
        manager.Close();
        var previous = manager.FlushAsync();
        session = null;
        Assert.AreEqual(UniTaskStatus.Succeeded, manager.FlushAsync().Status);
        session = "second";
        manager.Resume(State());
        Assert.AreEqual(2, manager.Unread);
        Assert.IsFalse(manager.CoverSeen);
        Assert.AreEqual("equipment", manager.LastCategory);
        Assert.IsTrue(manager.Open());
        manager.Display("synergy");
        manager.Close();
        var current = manager.FlushAsync();
        Assert.AreEqual(2, sent.Count);
        CollectionAssert.AreEqual(new[] { "S01" }, sent[1].Seen);
        first.TrySetResult(oldSuccess);
        previous.GetAwaiter().GetResult();
        manager.Restore(State());
        Assert.AreEqual(1, manager.Unread);
        Assert.IsFalse(manager.CoverSeen);
        Assert.AreEqual(UniTaskStatus.Pending, current.Status);
        second.TrySetResult(true);
        current.GetAwaiter().GetResult();
        manager.FlushAsync().GetAwaiter().GetResult();
        Assert.AreEqual(2, sent.Count);
    }

    [Test]
    public void LateSaveFromPreviousRunCannotConfirmUnsentRetry()
    {
        var status = new RequestStatusManager();
        var first = new UniTaskCompletionSource<bool>();
        var sent = new List<CodexProgressDto>();
        var repository = new CodexRepository(delta =>
        {
            sent.Add(delta);
            return sent.Count == 1 ? first.Task : UniTask.FromResult(true);
        });
        var manager = new CodexManager(_master, repository, new BuffManager(status, new BuffTimer(() => 0)), status, null);
        string run = "first";
        manager.RequestContext = () => ("session", run);
        manager.Resume(State());
        Assert.IsTrue(manager.Open());
        manager.Display("relic");
        manager.Close();
        var previous = manager.FlushAsync();
        run = "next";
        manager.Resume(State());
        first.TrySetResult(true);
        previous.GetAwaiter().GetResult();
        manager.FlushAsync().GetAwaiter().GetResult();
        Assert.AreEqual(2, sent.Count);
        CollectionAssert.AreEqual(new[] { "R20" }, sent[1].Seen);
    }

    private class ProgressSaves : PlayStateRepository
    {
        public ProgressSaves() : base(null)
        {
        }

        public List<PlayStateDto> Sent { get; } = new();

        public override UniTask<bool> SaveAsync(PlayStateDto state)
        {
            Sent.Add(state);
            return UniTask.FromResult(Sent.Count > 1);
        }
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
