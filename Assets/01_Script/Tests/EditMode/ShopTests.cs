using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;

public class ShopTests
{
    private sealed class DelayedShopRepository : ShopRepository
    {
        public DelayedShopRepository() : base(null) { }

        public UniTaskCompletionSource<RpcResponseDto<ShopResponseDto>> Reply { get; } = new();
        public int Calls { get; private set; }

        public override UniTask<RpcResponseDto<ShopResponseDto>> ToggleAsync(long version, ShopSlotDto slot)
        {
            Calls++;
            return Reply.Task;
        }

        public override UniTask<RpcResponseDto<ShopResponseDto>> RefreshAsync(long version)
        {
            Calls++;
            return Reply.Task;
        }

        public override UniTask<RpcResponseDto<ShopResponseDto>> PurchaseAsync(long version, ShopSlotDto slot, int? replace)
        {
            Calls++;
            return Reply.Task;
        }
    }

    private MasterDataManager _master;
    private RequestStatusManager _status;
    private BuffManager _buffs;
    private ShopManager _shop;
    private ShopProbabilityDto[] _table;
    private ShopStateDto _snapshot;

    [SetUp]
    public void Setup()
    {
        // SQL을 실행하지 않고 기획 JSON을 읽는다.
        var rows = new List<BalanceRuleDto>();
        string path = Path.Combine(Application.dataPath, "../supabase/migrations/20261222193000_shop_rules.sql");
        foreach (var line in File.ReadLines(path))
        {
            var match = Regex.Match(line, @"'shop','(\w+)',(\d+),'(\{.*\})'");
            if (match.Success)
            {
                rows.Add(new BalanceRuleDto
                {
                    SystemType = "shop",
                    ContentId = match.Groups[1].Value,
                    RuleLevel = int.Parse(match.Groups[2].Value),
                    RuleData = JsonSerializer.Deserialize<JsonElement>(match.Groups[3].Value)
                });
            }
        }

        var rules = new BalanceRuleSet("0.1.0", rows);
        _table = rules.GetAll("shop", "shop_probability_table").Select(BalanceRuleSet.Read<ShopProbabilityDto>).ToArray();
        _master = new MasterDataManager(null, null, null);
        typeof(MasterDataManager).GetProperty(nameof(MasterDataManager.Rules)).GetSetMethod(true).Invoke(_master, new object[] { rules });
        _status = new RequestStatusManager();
        _buffs = new BuffManager(_status, new BuffTimer(() => 0));
        _shop = new ShopManager(null, _master, _status, null, null, null, _buffs);
        _snapshot = new ShopStateDto
        {
            Slots = Enumerable.Range(0, 3).Select(i => new ShopSlotDto { SlotIndex = i, RelicId = $"R0{i + 1}" }).ToArray(),
            ShopVersion = 7,
            HasNew = true
        };
    }

    private void LoadCatalog()
    {
        var rows = _master.Rules.GetAll("shop", "shop_config").Concat(_master.Rules.GetAll("shop", "shop_probability_table")).ToList();
        foreach (var file in new[] { "20261222153000_relic_rules.sql", "20261222180000_synergy_rules.sql" })
        {
            string path = Path.Combine(Application.dataPath, "../supabase/migrations", file);
            foreach (string line in File.ReadLines(path))
            {
                var match = Regex.Match(line, @"'(relic|synergy)',\s*'(\w+)',\s*(\d+),\s*'(\{.*\})'");
                if (match.Success)
                {
                    rows.Add(new BalanceRuleDto
                    {
                        SystemType = match.Groups[1].Value,
                        ContentId = match.Groups[2].Value,
                        RuleLevel = int.Parse(match.Groups[3].Value),
                        RuleData = JsonSerializer.Deserialize<JsonElement>(match.Groups[4].Value)
                    });
                }
            }
        }

        rows.Add(new BalanceRuleDto
        {
            SystemType = "currency",
            ContentId = "currency_config",
            RuleData = JsonSerializer.Deserialize<JsonElement>(@"{""max_ether"":999}")
        });
        typeof(MasterDataManager).GetProperty(nameof(MasterDataManager.Rules))
            .GetSetMethod(true).Invoke(_master, new object[] { new BalanceRuleSet("0.1.0", rows) });
    }

    [TestCase("move")]
    [TestCase("ether")]
    [TestCase("multiplier")]
    [TestCase("differentOffer")]
    [TestCase("shortage")]
    [TestCase("cancel")]
    [TestCase("pendingSelection")]
    [TestCase("unchanged")]
    public void ReplacementRequiresCurrentEquipmentAndSettlement(string change)
    {
        LoadCatalog();
        var relics = new RelicManager(_master, null, _status);
        relics.Apply(new RelicChangesDto
        {
            Relics = new[]
            {
                new UserRelicDto { SlotIndex = 0, RelicId = "R01", PurchasePrice = 1 },
                new UserRelicDto { SlotIndex = 1, RelicId = "R06", PurchasePrice = 1 },
                new UserRelicDto { SlotIndex = 2, RelicId = "R17", PurchasePrice = 8 }
            }
        });
        var currency = new CurrencyManager(_master);
        currency.ApplySnapshot(new CurrencySnapshotDto
        {
            RunStats = new CurrencyRunStatsDto(),
            LifetimeStats = new CurrencyLifetimeStatsDto()
        });
        var synergy = new SynergyManager(_master, relics);
        var server = new DelayedShopRepository();
        var shop = new ShopManager(server, _master, _status, currency, relics, synergy, _buffs);
        _snapshot.Slots[0].RelicId = "R07";
        shop.Restore(_snapshot);
        var view = new GetShopViewUseCase(shop, new GetSynergyCandidatesUseCase(synergy), new PreviewSynergyChangeUseCase(synergy));
        var card = view.ExecuteAsync(99, 0).GetAwaiter().GetResult().Cards[0];
        Assert.AreEqual(ShopPurchaseState.ReplaceAvailable, card.State);
        Assert.AreEqual(3, card.Choices[2].Balance);
        CollectionAssert.Contains(card.Choices[2].Synergy.Activated, "S01");
        CollectionAssert.DoesNotContain(card.Choices[0].Synergy.Activated, "S01");
        CollectionAssert.Contains(relics.GetEquippedIds(), "R17");
        Assert.AreEqual(0, currency.Balance.Ether);

        Assert.IsTrue(shop.SetOpen(true));
        var current = relics.GetSlots().Summary(0).Slots;
        switch (change)
        {
            case "pendingSelection":
                CheckPendingSelection(card, shop);
                Assert.AreEqual(0, server.Calls);
                Assert.AreEqual(0, currency.Balance.Ether);
                CollectionAssert.AreEqual(new[] { "R01", "R06", "R17" }, relics.GetEquippedIds());
                Assert.IsTrue(shop.SetOpen(false));
                return;
            case "cancel":
                var decision = new UniTaskCompletionSource<bool>();
                var pending = shop.ApproveAsync(7, () => UniTask.FromResult<bool?>(true), () => decision.Task);
                Assert.IsFalse(shop.CanInteract);
                decision.TrySetResult(false);
                Assert.IsFalse(pending.GetAwaiter().GetResult());
                Assert.IsTrue(shop.CanInteract);
                Assert.AreEqual(0, server.Calls);
                Assert.AreEqual(0, currency.Balance.Ether);
                var again = view.ExecuteAsync(99, 0).GetAwaiter().GetResult().Cards[0];
                Assert.AreEqual(4, again.Choices[2].Move.Refund);
                Assert.AreEqual(3, again.Choices[2].Balance);
                CollectionAssert.AreEqual(new[] { "S01" }, again.Choices[2].Synergy.Activated);
                CollectionAssert.DoesNotContain(again.Choices[0].Synergy.Activated, "S01");
                CollectionAssert.AreEqual(new[] { "R01", "R06", "R17" }, current.Select(s => s.RelicId));
                Assert.IsTrue(shop.SetOpen(false));
                return;
            case "move":
                current = relics.GetSlots().Move(2, 3, 0).After.Slots;
                break;
            case "ether":
                currency.ApplySnapshot(new CurrencySnapshotDto
                {
                    Ether = 1,
                    RunStats = new CurrencyRunStatsDto(),
                    LifetimeStats = new CurrencyLifetimeStatsDto()
                });
                break;
            case "multiplier":
                current[0].Multiplier = 1.5m;
                break;
        }

        relics.Apply(new RelicChangesDto { Relics = current });
        int redraws = 0;
        shop.Changed += () => redraws++;
        var reply = new RpcResponseDto<ShopResponseDto> { ErrorCode = RpcErrorCode.VersionConflict };
        server.Reply.TrySetResult(reply);
        var purchase = new PurchaseRelicUseCase(shop);
        var slot = change == "differentOffer" ? _snapshot.Slots[1] : card.Slot;
        var option = change == "shortage" ? card.Choices.First(c => c.Missing > 0) : card.Choices[2];
        var response = purchase.ExecuteAsync(7, slot, option).GetAwaiter().GetResult();
        if (change == "unchanged")
        {
            Assert.AreSame(reply, response);
            Assert.AreEqual(1, server.Calls);
            Assert.AreEqual(0, redraws);
        }
        else
        {
            var error = change == "shortage" ? RpcErrorCode.InsufficientEther : RpcErrorCode.InvalidRelic;
            Assert.AreEqual(error, response.ErrorCode);
            Assert.AreEqual(0, server.Calls);
            Assert.AreEqual(1, redraws);
        }

        Assert.AreEqual(ShopState.Idle, shop.State);
        Assert.AreEqual(change == "move" ? 3 : 2, relics.GetSlots().Summary(0).Slots.Last().SlotIndex);
        shop.SetOpen(false);
    }

    private static void CheckPendingSelection(ShopCard card, ShopManager shop)
    {
        var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/02_Prefab/Shop/Shop.prefab");
        var panel = Object.Instantiate(prefab.GetComponentInChildren<ShopReplaceView>(true));
        try
        {
            var fields = new UnityEditor.SerializedObject(panel);
            var slots = fields.FindProperty("_slots");
            var detail = (TMPro.TMP_Text)fields.FindProperty("_detail").objectReferenceValue;
            void Choose(int index)
            {
                var button = (UnityEngine.UI.Button)slots.GetArrayElementAtIndex(index).objectReferenceValue;
                button.onClick.Invoke();
            }

            var open = new OpenShopUseCase(shop);
            var icon = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/03_Sprite/UI/Icons/IC14_Check.png");
            var keys = new List<string>();
            var bind = typeof(ShopReplaceView).GetMethod("BindIcons", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            bind.Invoke(panel, new object[] { (System.Func<string, Sprite>)(key => { keys.Add(key); return icon; }) });
            panel.Show(card, open, _ => Assert.Fail("취소한 교체 구매"));
            Assert.AreEqual(card.Choices.Select(choice => choice.RemovedAssetKey), keys);
            Assert.That(keys, Has.All.Not.Null.And.Not.Empty);
            int[] Marked()
            {
                var marks = fields.FindProperty("_marks");
                return Enumerable.Range(0, marks.arraySize)
                    .Where(i => ((GameObject)marks.GetArrayElementAtIndex(i).objectReferenceValue).activeSelf).ToArray();
            }
            Assert.That(Marked(), Is.Empty);
            var scroll = detail.GetComponentInParent<UnityEngine.UI.ScrollRect>(true);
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

            Read();
            Choose(2);
            AssertTop();
            Assert.AreEqual(new[] { 2 }, Marked());
            string selected = detail.text;
            Read();
            Choose(2);
            Assert.AreEqual(500, scroll.velocity.y);
            Assert.IsTrue(detail.enableAutoSizing);
            StringAssert.Contains("제우스의 번개 반환 4", selected);
            StringAssert.Contains("신규 불굴의 쐐기 구매 1 에테르", selected);
            StringAssert.Contains("순증 3 에테르 · 잔액 3", selected);
            StringAssert.Contains(card.Choices[2].Synergy.Describe(), selected);
            var check = new UniTaskCompletionSource<bool?>();
            var decision = new UniTaskCompletionSource<bool>();
            var pending = open.ApproveAsync(7, () => check.Task, () => decision.Task);
            Choose(0);
            Assert.AreEqual(selected, detail.text);
            check.TrySetResult(true);
            Choose(1);
            decision.TrySetResult(false);
            Assert.IsFalse(pending.GetAwaiter().GetResult());
            Assert.AreEqual(selected, detail.text);
            Assert.AreEqual(500, scroll.velocity.y);
            Choose(0);
            AssertTop();
            StringAssert.Contains("행운의 청동 동전 반환 0", detail.text);
            StringAssert.Contains("1 에테르 부족", detail.text);
            StringAssert.Contains(card.Choices[0].Synergy.Describe(), detail.text);
            StringAssert.DoesNotContain("제우스의 번개", detail.text);
            Read();
            panel.Show(card, open, _ => Assert.Fail("취소한 교체 구매"));
            AssertTop();
        }
        finally
        {
            Object.DestroyImmediate(panel.gameObject);
        }
    }

    [Test]
    public void ReplacingR15CompletesBothHintsAndReplayKeepsReadRecords()
    {
        LoadCatalog();
        var server = new DelayedShopRepository();
        var relics = new RelicManager(_master, null, _status);
        var synergy = new SynergyManager(_master, relics);
        var currency = new CurrencyManager(_master);
        var shop = new ShopManager(server, _master, _status, currency, relics, synergy, _buffs);
        var equipment = new EquipmentManager(_master);
        var run = new RunStateManager(currency, equipment, relics, synergy, _buffs, shop);
        var requests = new GameRequestManager(null, null, null, new RunVersion());
        var sell = new SellManager(null, _master, _status, currency, equipment, relics, _buffs, shop, run);
        var enhance = new EnhanceManager(null, _master, requests, _status, currency, equipment, _buffs, sell, run, () => 0);
        var initial = JsonSerializer.Deserialize<JsonElement>(@"{
            ""relics"":[{""slot_index"":0,""relic_id"":""R07""},{""slot_index"":1,""relic_id"":""R11""},
                {""slot_index"":2,""relic_id"":""R18""},{""slot_index"":3,""relic_id"":""R01"",""multiplier"":1.75},
                {""slot_index"":4,""relic_id"":""R15"",""purchase_price"":4}],
            ""currency"":{""ether"":4,""run_stats"":{},""lifetime_stats"":{}},
            ""enhance"":{""target_level"":15,""combo"":3,""preview"":{""cost"":100,""is_free"":false}},
            ""shop"":{""shop_version"":7,""slots"":[{""slot_index"":0,""relic_id"":""R06""},
                {""slot_index"":1,""relic_id"":""R02""},{""slot_index"":2,""relic_id"":""R03""}]}}");
        enhance.ApplyStateChanges(initial);
        run.Restore(initial);
        var view = new GetShopViewUseCase(shop, new GetSynergyCandidatesUseCase(synergy), new PreviewSynergyChangeUseCase(synergy));
        var card = view.ExecuteAsync(15, 3).GetAwaiter().GetResult().Cards[0];
        var replace = card.Choices[4];
        Assert.IsTrue(card.HighlightSynergy);
        CollectionAssert.AreEqual(new[] { "S01", "S03" }, replace.Synergy.Activated);
        string detail = replace.Description();
        StringAssert.StartsWith("공명의 수정 반환", detail);
        StringAssert.Contains("신규 대장장이의 부적 구매 1 에테르", detail);
        StringAssert.Contains(card.Relic.EffectText, detail);
        StringAssert.Contains("인접 증폭 행운의 청동 동전 ×", detail);
        StringAssert.DoesNotContain("R15", detail);
        StringAssert.DoesNotContain("R01", detail);
        Assert.IsTrue(shop.SetOpen(true));
        var buying = new PurchaseRelicUseCase(shop).ExecuteAsync(7, card.Slot, replace);
        var reply = JsonSerializer.Deserialize<RpcResponseDto<ShopResponseDto>>(@"{
            ""success"":true,""result"":{""relic_id"":""R06"",""replaced_relic_id"":""R15"",""relic_slot"":4,
                ""synergy"":{""discovered"":[],""activated"":[{""synergy_id"":""S01"",""tier"":""first_completion""},
                    {""synergy_id"":""S03"",""tier"":""completed_before""}],""deactivated"":[],""is_dual"":true}},
            ""state_changes"":{
                ""relics"":[{""slot_index"":0,""relic_id"":""R07""},{""slot_index"":1,""relic_id"":""R11""},
                    {""slot_index"":2,""relic_id"":""R18""},{""slot_index"":3,""relic_id"":""R01"",""multiplier"":1},
                    {""slot_index"":4,""relic_id"":""R06""}],
                ""synergy"":{""active_ids"":[""S01"",""S03""],""pending"":[]},
                ""synergy_records"":[{""category"":""synergy"",""content_id"":""S01"",""status"":""registered"",""is_new"":true},
                    {""category"":""synergy"",""content_id"":""S03"",""status"":""registered"",""is_new"":false}],
                ""shop"":{""shop_version"":7,""slots"":[{""slot_index"":0,""relic_id"":""R06"",""is_purchased"":true},
                    {""slot_index"":1,""relic_id"":""R02""},{""slot_index"":2,""relic_id"":""R03""}]},
                ""enhance"":{""preview"":{""cost"":100,""is_free"":false}}}}");
        enhance.ApplyStateChanges(reply.StateChanges);
        server.Reply.TrySetResult(reply);
        Assert.IsTrue(buying.GetAwaiter().GetResult().Success);
        Assert.IsTrue(shop.SetOpen(false));
        run.Apply(reply.StateChanges);
        synergy.ApplyPurchase(reply.Result.Synergy);
        Assert.IsFalse(view.ExecuteAsync(15, 3).GetAwaiter().GetResult().Cards[0].HighlightSynergy);
        Assert.AreEqual(15, enhance.TargetLevel);
        CollectionAssert.AreEqual(new[] { "S01" }, synergy.GetStatus().Where(s => s.IsNew).Select(s => s.SynergyId));

        // 도감을 읽고 이어하기를 마친 뒤 같은 최초 완성 이벤트가 다시 전달된다.
        var resumed = JsonSerializer.SerializeToElement(new
        {
            relics = reply.StateChanges.GetProperty("relics"),
            synergy = reply.StateChanges.GetProperty("synergy"),
            synergy_records = new[] { "S01", "S03" }.Select(id => new
            {
                category = "synergy",
                content_id = id,
                status = "registered",
                is_new = false
            }),
            enhance = initial.GetProperty("enhance")
        });
        enhance.ApplyStateChanges(resumed);
        run.Restore(resumed);
        run.Restore(resumed);
        synergy.ApplyPurchase(reply.Result.Synergy);
        var status = synergy.GetStatus();
        CollectionAssert.AreEqual(replace.Synergy.Activated, status.Where(s => s.IsActive).Select(s => s.SynergyId));
        Assert.AreEqual(1m, relics.GetSlots().Summary(3).Slots[3].Multiplier);
        Assert.AreEqual(enhance.Cost, relics.EnhancePreview.GetProperty("preview").GetProperty("cost").GetInt64());
        Assert.IsFalse(status.Any(s => s.IsNew));
    }

    private ShopManager OpenShop(DelayedShopRepository server, RelicManager relics = null)
    {
        var shop = new ShopManager(server, _master, _status, new CurrencyManager(_master), relics, null, _buffs);
        shop.Restore(_snapshot);
        Assert.IsTrue(shop.SetOpen(true));
        return shop;
    }

    [TestCase("transfer")]
    [TestCase("stale")]
    [TestCase("replaced")]
    public void LockTransferRejectsStaleClicksAtSameShopVersion(string outcome)
    {
        var server = new DelayedShopRepository();
        var currency = new CurrencyManager(_master);
        currency.ApplySnapshot(new CurrencySnapshotDto
        {
            Ether = 4,
            RunStats = new CurrencyRunStatsDto(),
            LifetimeStats = new CurrencyLifetimeStatsDto()
        });
        var shop = new ShopManager(server, _master, _status, currency, null, null, _buffs);
        _snapshot.Slots[0].IsLocked = true;
        shop.Restore(_snapshot);
        Assert.IsTrue(shop.SetOpen(true));
        var toggle = new ToggleShopLockUseCase(shop);
        int sounds = 0;
        var pending = toggle.ExecuteAsync(7, _snapshot.Slots[1], _ =>
        {
            Assert.IsTrue(shop.Snapshot.Slots[1].IsLocked);
            sounds++;
            return UniTask.CompletedTask;
        });
        Assert.AreEqual(0, sounds);
        Assert.IsTrue(_status.IsInputLocked);
        Assert.IsTrue(shop.Snapshot.Slots[0].IsLocked);
        Assert.IsFalse(shop.Snapshot.Slots[1].IsLocked);
        Assert.IsNull(toggle.ExecuteAsync(7, _snapshot.Slots[1]).GetAwaiter().GetResult());

        var updated = new ShopStateDto
        {
            ShopVersion = 7,
            Slots = _snapshot.Slots.Select(s => new ShopSlotDto
            {
                SlotIndex = s.SlotIndex,
                RelicId = s.RelicId,
                IsLocked = s.SlotIndex == (outcome == "stale" ? 0 : 1)
            }).ToArray()
        };
        if (outcome == "replaced")
        {
            (updated.Slots[0].RelicId, updated.Slots[2].RelicId) = (updated.Slots[2].RelicId, updated.Slots[0].RelicId);
        }
        server.Reply.TrySetResult(new RpcResponseDto<ShopResponseDto>
        {
            Success = true,
            StateChanges = JsonSerializer.SerializeToElement(new { shop = updated })
        });
        if (outcome != "transfer")
        {
            Assert.Throws<JsonException>(() => pending.GetAwaiter().GetResult());
            Assert.AreSame(_snapshot, shop.Snapshot);
            Assert.AreEqual(0, sounds);
            Assert.IsTrue(shop.CanInteract);
            Assert.IsTrue(shop.SetOpen(false));
            return;
        }
        Assert.IsTrue(pending.GetAwaiter().GetResult().Success);
        Assert.IsTrue(shop.CanInteract);
        Assert.AreEqual(4, currency.Balance.Ether);
        Assert.IsNull(toggle.ExecuteAsync(7, _snapshot.Slots[0]).GetAwaiter().GetResult());
        Assert.IsNull(toggle.ExecuteAsync(7, _snapshot.Slots[1]).GetAwaiter().GetResult());
        Assert.AreEqual(1, server.Calls);
        Assert.IsTrue(shop.SetOpen(false));
        Assert.IsTrue(shop.SetOpen(true));
        Assert.AreEqual(1, shop.Snapshot.Slots.Single(s => s.IsLocked).SlotIndex);
        Assert.AreEqual(1, sounds);
        Assert.IsTrue(shop.SetOpen(false));
    }

    [Test]
    public void RejectedUnlockLeavesTheOriginalLockAndReleasesInput()
    {
        var server = new DelayedShopRepository();
        _snapshot.Slots[2].IsLocked = true;
        var shop = OpenShop(server);
        var toggle = new ToggleShopLockUseCase(shop);
        var pending = toggle.ExecuteAsync(7, _snapshot.Slots[2],
            _ => throw new System.InvalidOperationException("거절된 잠금 해제음"));
        server.Reply.TrySetResult(new RpcResponseDto<ShopResponseDto> { ErrorCode = RpcErrorCode.VersionConflict });
        Assert.AreEqual(RpcErrorCode.VersionConflict, pending.GetAwaiter().GetResult().ErrorCode);
        Assert.AreEqual(1, server.Calls);
        Assert.AreSame(_snapshot, shop.Snapshot);
        Assert.IsTrue(shop.Snapshot.Slots[2].IsLocked);
        Assert.IsTrue(shop.CanInteract);
        Assert.IsTrue(shop.SetOpen(false));
        Assert.IsFalse(_buffs.IsTimerPaused);
    }

    [TestCase(false, false, null)]
    [TestCase(true, false, null)]
    [TestCase(false, true, null)]
    [TestCase(true, true, null)]
    [TestCase(true, false, "codex")]
    [TestCase(false, false, "synergy")]
    public void PurchaseUpdatesOnlyCurrentManagersBeforeAnimation(bool replace, bool restored, string invalid)
    {
        LoadCatalog();
        var server = new DelayedShopRepository();
        var relics = new RelicManager(_master, null, _status);
        var synergy = new SynergyManager(_master, relics);
        var currency = new CurrencyManager(_master);
        var codex = new CodexManager(_master, null, _buffs, _status, null, relics);
        var shop = new ShopManager(server, _master, _status, currency, relics, synergy, _buffs, codex);
        if (replace)
        {
            _snapshot.Slots[0].RelicId = "R07";
            relics.Apply(new RelicChangesDto
            {
                Relics = new[]
                {
                    new UserRelicDto { SlotIndex = 0, RelicId = "R01", PurchasePrice = 1 },
                    new UserRelicDto { SlotIndex = 1, RelicId = "R06", PurchasePrice = 1 },
                    new UserRelicDto { SlotIndex = 2, RelicId = "R17", PurchasePrice = 8 }
                }
            });
        }
        currency.ApplySnapshot(new CurrencySnapshotDto
        {
            Ether = replace ? 0 : 4,
            RunStats = new CurrencyRunStatsDto(),
            LifetimeStats = new CurrencyLifetimeStatsDto()
        });
        _snapshot.Slots[0].IsLocked = true;
        shop.Restore(_snapshot);
        Assert.IsTrue(shop.SetOpen(true));
        var purchase = new PurchaseRelicUseCase(shop);
        var slot = _snapshot.Slots[0];
        int plays = 0;
        var choice = replace ? shop.View(99, 0, 0, 0).Cards[0].Choices[2] : null;
        var action = purchase.ExecuteAsync(7, slot, choice, result =>
        {
            plays++;
            Assert.AreEqual(ShopState.Animating, shop.State);
            Assert.IsTrue(shop.Snapshot.Slots[0].IsPurchased);
            Assert.IsFalse(shop.Snapshot.Slots[0].IsLocked);
            CollectionAssert.Contains(relics.GetEquippedIds(), result.RelicId);
            Assert.AreEqual(3, currency.Balance.Ether);
            Assert.AreEqual("S01", synergy.Pending.Single().SourceSynergyId);
            Assert.AreEqual(1, codex.Unread);
            Assert.IsFalse(codex.Open());
            Assert.IsTrue(_buffs.IsTimerPaused);
            return UniTask.CompletedTask;
        });
        Assert.IsNull(purchase.ExecuteAsync(7, slot, choice).GetAwaiter().GetResult());
        Assert.AreEqual(1, server.Calls);
        Assert.IsTrue(shop.Snapshot.Slots[0].IsLocked);
        var resumed = new ShopStateDto { ShopVersion = 7, Slots = _snapshot.Slots.ToArray() };
        if (restored)
        {
            shop.Restore(resumed);
        }
        var slots = _snapshot.Slots.ToArray();
        slots[0] = new ShopSlotDto { RelicId = slot.RelicId, IsPurchased = true };
        server.Reply.TrySetResult(new RpcResponseDto<ShopResponseDto>
        {
            Success = true,
            Result = new ShopResponseDto { RelicId = slot.RelicId },
            StateChanges = JsonSerializer.SerializeToElement(new
            {
                shop = new ShopStateDto { ShopVersion = 8, Slots = slots },
                relics = replace ? new[]
                {
                    new UserRelicDto { SlotIndex = 0, RelicId = "R01" },
                    new UserRelicDto { SlotIndex = 1, RelicId = "R06" },
                    new UserRelicDto { SlotIndex = 2, RelicId = slot.RelicId }
                } : new[] { new UserRelicDto { RelicId = slot.RelicId } },
                currency = new CurrencySnapshotDto
                {
                    Ether = 3,
                    RunStats = new CurrencyRunStatsDto(),
                    LifetimeStats = new CurrencyLifetimeStatsDto()
                },
                synergy_records = invalid == "synergy" ? null : new SynergyRecordDto[0],
                synergy = new { pending = new[] { new PendingEffectDto { SourceSynergyId = "S01", RemainingUses = 1 } } },
                codex = new CodexStateDto
                {
                    Growth = new CodexGrowthDto { Registered = 1, Target = invalid == "codex" ? 0 : 55 },
                    Entries = new[] { new CodexEntryDto { Category = "relic", ContentId = slot.RelicId, Status = "registered", IsNew = true } }
                }
            })
        });
        if (invalid != null)
        {
            Assert.Throws<JsonException>(() => action.GetAwaiter().GetResult());
            Assert.AreEqual(0, plays);
            Assert.AreSame(_snapshot, shop.Snapshot);
            Assert.IsTrue(shop.Snapshot.Slots[0].IsLocked);
            Assert.AreEqual(replace ? 0 : 4, currency.Balance.Ether);
            CollectionAssert.DoesNotContain(relics.GetEquippedIds(), slot.RelicId);
            Assert.IsEmpty(synergy.Pending);
            Assert.AreEqual(0, codex.Unread);
            Assert.IsTrue(shop.CanInteract);
            Assert.IsTrue(shop.SetOpen(false));
            Assert.IsFalse(_buffs.IsTimerPaused);
            return;
        }
        var reply = action.GetAwaiter().GetResult();
        Assert.IsFalse(_status.IsInputLocked);
        if (restored)
        {
            Assert.IsNull(reply);
            Assert.AreSame(resumed, shop.Snapshot);
            Assert.AreEqual(0, plays);
            Assert.AreEqual(0, codex.Unread);
            Assert.AreEqual(replace ? 0 : 4, currency.Balance.Ether);
            CollectionAssert.DoesNotContain(relics.GetEquippedIds(), slot.RelicId);
            Assert.IsTrue(shop.SetOpen(false));
            return;
        }
        Assert.IsTrue(reply.Success);
        Assert.IsNull(purchase.ExecuteAsync(8, slot, choice).GetAwaiter().GetResult());
        Assert.AreEqual(1, server.Calls);
        Assert.AreEqual(1, plays);
        Assert.IsTrue(shop.SetOpen(false));
        Assert.IsTrue(codex.Open());
        codex.Close();
        Assert.IsFalse(_buffs.IsTimerPaused);
    }

    [TestCase(false)]
    [TestCase(true)]
    public void RejectedPurchaseDoesNotPlayOrConsumeSlot(bool reload)
    {
        var server = new DelayedShopRepository();
        var shop = OpenShop(server);
        var action = new PurchaseRelicUseCase(shop).ExecuteAsync(7, _snapshot.Slots[0], null,
            _ => throw new System.InvalidOperationException("거절된 구매 연출"));
        if (reload)
        {
            shop.Restore(new ShopStateDto { ShopVersion = 8, Slots = _snapshot.Slots });
        }
        server.Reply.TrySetResult(new RpcResponseDto<ShopResponseDto> { ErrorCode = RpcErrorCode.InvalidRelic });
        Assert.AreEqual(RpcErrorCode.InvalidRelic, action.GetAwaiter().GetResult().ErrorCode);
        Assert.AreEqual(reload ? 8 : 7, shop.Snapshot.ShopVersion);
        Assert.IsFalse(shop.Snapshot.Slots[0].IsPurchased);
        Assert.IsTrue(shop.CanInteract);
        Assert.IsTrue(shop.SetOpen(false));
    }

    [Test]
    public void RefreshBlocksMovesUntilAnimationEnds()
    {
        var server = new DelayedShopRepository();
        var relics = new RelicManager(_master, null, _status);
        var shop = OpenShop(server, relics);
        var refresh = new RefreshShopUseCase(shop);
        var animation = new UniTaskCompletionSource();
        bool lockedOnChange = false;
        shop.Changed += () => lockedOnChange = _status.IsInputLocked;
        Assert.IsNull(refresh.ExecuteAsync(6).GetAwaiter().GetResult());
        var action = refresh.ExecuteAsync(7, _ => animation.Task);
        Assert.AreEqual(ShopState.Requesting, shop.State);
        Assert.IsNull(refresh.ExecuteAsync(7).GetAwaiter().GetResult());
        Assert.AreEqual(1, server.Calls);
        Assert.AreEqual(7, shop.Snapshot.ShopVersion);
        var next = new ShopStateDto { ShopVersion = 8, Slots = _snapshot.Slots };
        server.Reply.TrySetResult(new RpcResponseDto<ShopResponseDto>
        {
            Success = true,
            StateChanges = JsonSerializer.SerializeToElement(new { shop = next })
        });
        Assert.AreEqual(8, shop.Snapshot.ShopVersion);
        Assert.AreEqual(ShopState.Animating, shop.State);
        Assert.IsTrue(lockedOnChange);
        Assert.IsNull(relics.MoveAsync(0, 1).GetAwaiter().GetResult());
        Assert.IsFalse(shop.SetOpen(false));
        Assert.IsNull(refresh.ExecuteAsync(8).GetAwaiter().GetResult());
        Assert.AreEqual(1, server.Calls);
        animation.TrySetResult();
        Assert.IsTrue(action.GetAwaiter().GetResult().Success);
        Assert.IsTrue(shop.CanInteract);
        Assert.IsTrue(shop.SetOpen(false));
        Assert.IsFalse(_buffs.IsTimerPaused);
    }

    [TestCase(null, null, true)]
    [TestCase("other", "run", true)]
    [TestCase("session", "next", true)]
    [TestCase("other", "run", false)]
    public void RefreshDropsLateReplyBeforeNewSnapshot(string session, string run, bool success)
    {
        var server = new DelayedShopRepository();
        var shop = OpenShop(server);
        var version = new RunVersion();
        version.Start("run", 1);
        string current = "session";
        shop.RequestContext = () => (current, version.RunId);
        bool played = false;
        var action = shop.RefreshAsync(7, _ =>
        {
            played = true;
            return UniTask.CompletedTask;
        });
        current = session;
        version.Clear();
        if (run != null)
        {
            version.Start(run, 1);
        }
        var next = new ShopStateDto { ShopVersion = 8, Slots = _snapshot.Slots };
        server.Reply.TrySetResult(new RpcResponseDto<ShopResponseDto>
        {
            Success = success,
            StateChanges = JsonSerializer.SerializeToElement(new { shop = next })
        });
        Assert.IsNull(action.GetAwaiter().GetResult());
        Assert.IsFalse(played);
        Assert.AreEqual(7, shop.Snapshot.ShopVersion);
        Assert.IsFalse(_status.IsInputLocked);
        Assert.IsTrue(shop.SetOpen(false));
    }

    [Test]
    public void DetachedRefreshAppliesReplyWithoutPlayingEffects()
    {
        var server = new DelayedShopRepository();
        var shop = OpenShop(server);
        bool played = false;
        var action = shop.RefreshAsync(7, _ =>
        {
            played = true;
            return UniTask.CompletedTask;
        });
        shop.DetachView();
        Assert.IsFalse(_buffs.IsTimerPaused);
        Assert.IsTrue(_status.IsInputLocked);
        var next = new ShopStateDto { ShopVersion = 8, Slots = _snapshot.Slots };
        server.Reply.TrySetResult(new RpcResponseDto<ShopResponseDto>
        {
            Success = true,
            StateChanges = JsonSerializer.SerializeToElement(new { shop = next })
        });
        Assert.IsTrue(action.GetAwaiter().GetResult().Success);
        Assert.IsFalse(played);
        Assert.AreEqual(8, shop.Snapshot.ShopVersion);
        Assert.AreEqual(ShopState.Closed, shop.State);
        Assert.IsFalse(_status.IsInputLocked);
    }

    [Test]
    public void InterruptedAnimationReleasesOnlyShopLock()
    {
        var server = new DelayedShopRepository();
        var shop = OpenShop(server);
        var animation = new UniTaskCompletionSource();
        var action = shop.RefreshAsync(7, _ => animation.Task);
        server.Reply.TrySetResult(new RpcResponseDto<ShopResponseDto>
        {
            Success = true,
            StateChanges = JsonSerializer.SerializeToElement(new { shop = _snapshot })
        });
        Assert.AreEqual(ShopState.Animating, shop.State);
        using (_status.LockInput())
        {
            shop.DetachView();
            animation.TrySetCanceled();
            Assert.Catch<System.OperationCanceledException>(() => action.GetAwaiter().GetResult());
            Assert.IsTrue(_status.IsInputLocked);
        }

        Assert.AreEqual(ShopState.Closed, shop.State);
        Assert.IsFalse(_status.IsInputLocked);
        Assert.IsFalse(_buffs.IsTimerPaused);
    }

    [TestCase("empty")]
    [TestCase("unlocked")]
    [TestCase("replaced")]
    public void InvalidRefreshPreservesShopAndOtherManagers(string reason)
    {
        var server = new DelayedShopRepository();
        _snapshot.Slots[1].IsLocked = true;
        var shop = OpenShop(server);
        int changed = 0;
        shop.Changed += () => changed++;
        _buffs.Changed += () => changed++;
        var action = shop.RefreshAsync(7, null);
        var slots = _snapshot.Slots.ToArray();
        slots[1] = new ShopSlotDto
        {
            SlotIndex = 1,
            RelicId = reason == "empty" ? " " : reason == "unlocked" ? "R02" : "R19",
            IsLocked = reason != "unlocked"
        };
        server.Reply.TrySetResult(new RpcResponseDto<ShopResponseDto>
        {
            Success = true,
            StateChanges = JsonSerializer.SerializeToElement(new { shop = new { slots }, buffs = new object[0] })
        });
        Assert.Throws<JsonException>(() => action.GetAwaiter().GetResult());
        Assert.AreSame(_snapshot, shop.Snapshot);
        Assert.AreEqual(0, changed);
        Assert.IsTrue(shop.CanInteract);
        slots[1] = null;
        Assert.Throws<JsonException>(() => shop.Restore(new ShopStateDto { Slots = slots }));
        Assert.IsTrue(shop.SetOpen(false));
    }

    [Test]
    public void DestroyingViewDuringRequestReleasesOnlyShopPause()
    {
        _shop.Restore(_snapshot);
        var open = new OpenShopUseCase(_shop);
        Assert.IsTrue(_shop.SetOpen(true));
        _status.Begin();
        open.DetachView();
        open.DetachView();
        Assert.AreEqual(ShopState.Closed, _shop.State);
        Assert.IsTrue(_buffs.IsTimerPaused);
        _status.End();
        Assert.IsFalse(_buffs.IsTimerPaused);
        Assert.IsTrue(_shop.SetOpen(true));
        Assert.IsTrue(_shop.SetOpen(false));
    }

    [TestCase(0, 14, 70, 25, 5)]
    [TestCase(15, 29, 65, 28, 7)]
    [TestCase(30, 49, 55, 35, 10)]
    [TestCase(50, 74, 45, 40, 15)]
    [TestCase(75, 98, 35, 40, 25)]
    [TestCase(99, 100, 30, 40, 30)]
    public void BothEndsUseHighestLevel(int start, int end, int common, int rare, int legendary)
    {
        Assert.AreEqual(6, _table.Length);
        foreach (int level in new[] { start, end })
        {
            var row = ShopGradeWeightCalculator.Calculate(_table, level, new[] { "common", "rare", "legendary" });
            Assert.AreEqual(common, row.CommonWeight);
            Assert.AreEqual(rare, row.RareWeight);
            Assert.AreEqual(legendary, row.LegendaryWeight);
        }
    }

    [Test]
    public void BonusesPrecedeRedistribution()
    {
        var row = ShopGradeWeightCalculator.Calculate(_table, 99, new[] { "common", "legendary" }, 0.1m, 0.05m);
        Assert.AreEqual(30m, row.CommonWeight);
        Assert.AreEqual(0m, row.RareWeight);
        Assert.AreEqual(70m, row.LegendaryWeight);
    }

    [Test]
    public void RestoreRejectsBadSlotsAndLocks()
    {
        _snapshot.Slots[0].IsLocked = true;
        _snapshot.Slots[1].IsLocked = true;
        Assert.Throws<JsonException>(() => _shop.Restore(_snapshot));
        _snapshot.Slots[1].IsLocked = false;
        _snapshot.Slots[0].IsPurchased = true;
        Assert.Throws<JsonException>(() => _shop.Restore(_snapshot));
        _snapshot.Slots[0].IsPurchased = false;
        _snapshot.Slots[2].SlotIndex = 1;
        Assert.Throws<JsonException>(() => _shop.Restore(_snapshot));
        Assert.IsNull(_shop.Snapshot);
    }

    [Test]
    public void AutoRefreshDoesNotOpenAndPopupReleasesOnlyItsOwnPause()
    {
        _shop.Restore(_snapshot);
        Assert.AreEqual(ShopState.Closed, _shop.State);
        Assert.IsTrue(_shop.Snapshot.HasNew);
        var open = new OpenShopUseCase(_shop);
        Assert.IsTrue(open.ExecuteAsync(true).GetAwaiter().GetResult());
        Assert.IsTrue(_buffs.IsTimerPaused);
        Assert.IsTrue(open.CanInteract);
        _status.Begin();
        Assert.IsFalse(open.CanInteract);
        Assert.IsFalse(_shop.SetOpen(false));
        _status.End();
        Assert.IsNull(_shop.RefreshAsync(6, null).GetAwaiter().GetResult());
        using (_buffs.PauseTimer())
        {
            Assert.IsTrue(_shop.SetOpen(false));
            Assert.IsTrue(_buffs.IsTimerPaused);
        }

        Assert.IsFalse(_buffs.IsTimerPaused);
    }

    [TestCase(20, "순소비 2 에테르 · 잔액 18")]
    [TestCase(1, "필요 2 에테르 · 보유 1 · 1 에테르 부족")]
    public void ReplacementComparesProtectionAndSaleBonuses(int ether, string settlement)
    {
        LoadCatalog();
        var rules = _master.Rules;
        var catalog = rules.GetAll("relic", "relics").Select(BalanceRuleSet.Read<RelicDto>).ToDictionary(r => r.RelicId);
        var slots = new RelicSlots(new[]
        {
            new UserRelicDto { SlotIndex = 0, RelicId = "R02", PurchasePrice = 1 },
            new UserRelicDto { SlotIndex = 3, RelicId = "R11", PurchasePrice = 4 }
        }, rules);
        var offer = catalog["R13"];
        var option = new ShopReplacement(slots.Replace(3, offer, 0), ether, offer.Price, 999, catalog)
        {
            Synergy = new SynergyPreview { Activated = new string[0], Maintained = new string[0], Deactivated = new string[0] }
        };

        string text = option.Description();
        StringAssert.Contains("아테나의 방패 반환 2 에테르", text);
        StringAssert.Contains(catalog["R11"].EffectText, text);
        StringAssert.Contains("신규 미다스의 손 구매 4 에테르", text);
        StringAssert.Contains(offer.EffectText, text);
        StringAssert.Contains("보호 횟수 5 → 0", text);
        StringAssert.Contains($"판매가 ×1 → ×{1.75m:0.####}", text);
        StringAssert.Contains("추가 에테르 0 → 2", text);
        StringAssert.DoesNotContain("견습공의 망치", text);
        StringAssert.Contains(settlement, text);
    }

    [TestCase("noCatalog")]
    [TestCase("missingId")]
    [TestCase("nullEntry")]
    [TestCase("blankName")]
    [TestCase("nullName")]
    public void ReplacementHidesIdWhenNameIsUnavailable(string reason)
    {
        var catalog = reason switch
        {
            "noCatalog" => null,
            "missingId" => new Dictionary<string, RelicDto>(),
            "nullEntry" => new Dictionary<string, RelicDto> { ["R15"] = null },
            _ => new Dictionary<string, RelicDto> { ["R15"] = new RelicDto { Name = reason == "blankName" ? " " : null } }
        };
        var move = new RelicMovePreview
        {
            Removed = new UserRelicDto { RelicId = "R15" },
            Before = new RelicStatSummary(new UserRelicDto[0]),
            After = new RelicStatSummary(new UserRelicDto[0]),
            Refund = 2
        };
        var replacement = new ShopReplacement(move, 0, 1, 999, catalog)
        {
            Synergy = new SynergyPreview { Activated = new string[0], Maintained = new string[0], Deactivated = new string[0] }
        };
        string text = replacement.Description();
        StringAssert.StartsWith("알 수 없는 유물 반환 2", text);
        StringAssert.DoesNotContain("R15", text);
    }

    [Test]
    public void NetSettlementAndFiveCardStates()
    {
        var move = new RelicMovePreview { Refund = 4 };
        var option = new ShopReplacement(move, 999, 1, 999);
        Assert.AreEqual(999, option.Balance);
        Assert.AreEqual(3, option.Overflow);
        var card = new ShopCard { Slot = _snapshot.Slots[0], Relic = new RelicDto { Price = 4 } };
        card.Evaluate(false, true, 0);
        Assert.AreEqual(ShopPurchaseState.InsufficientEther, card.State);
        card.Choices = new[] { new ShopReplacement(move, 0, 4, 999) };
        card.Evaluate(false, true, 0);
        Assert.AreEqual(ShopPurchaseState.ReplaceAvailable, card.State);
        card.Evaluate(false, false, 4);
        Assert.AreEqual(ShopPurchaseState.ReplaceAvailable, card.State);
        card.Evaluate(false, true, 4);
        Assert.AreEqual(ShopPurchaseState.Available, card.State);
        card.Evaluate(true, true, 4);
        Assert.AreEqual(ShopPurchaseState.Unavailable, card.State);
        card.Slot.IsPurchased = true;
        card.Evaluate(true, true, 4);
        Assert.AreEqual(ShopPurchaseState.Purchased, card.State);
    }

    [TestCase(0, false)]
    [TestCase(1, true)]
    public void RefreshUsesPreviousFreeCountAndTurnsOnlyNewCards(int free, bool expectedFree)
    {
        LoadCatalog();
        var server = new DelayedShopRepository();
        _snapshot.FreeRefreshRemaining = free;
        _snapshot.Slots[1].IsLocked = true;
        var shop = OpenShop(server);
        var slots = new[]
        {
            new ShopSlotDto { SlotIndex = 0, RelicId = "R17", IsNewSlot = true },
            new ShopSlotDto { SlotIndex = 1, RelicId = "R02", IsLocked = true, IsNewSlot = true },
            new ShopSlotDto { SlotIndex = 2, RelicId = "R04", IsNewSlot = true }
        };
        var result = new ShopResponseDto();
        server.Reply.TrySetResult(new RpcResponseDto<ShopResponseDto>
        {
            Success = true,
            Result = result,
            StateChanges = JsonSerializer.SerializeToElement(new { shop = new ShopStateDto { ShopVersion = 8, Slots = slots } })
        });
        shop.RefreshAsync(7, _ => UniTask.CompletedTask).GetAwaiter().GetResult();
        Assert.AreEqual(expectedFree, result.FreeRefresh);
        CollectionAssert.AreEqual(new[] { 2, 0 }, result.RefreshOrder);
        Assert.AreEqual(1, result.NewLegendaryCount);
    }

    [TestCase("R01", "R02", true, 0, "Refresh", 0.3f)]
    [TestCase("R01", "R18", true, 1, "Legendary", 0.7f)]
    [TestCase("R19", "R18", true, 2, "Legendary", 0.7f)]
    [TestCase("R19", "R18", false, 3, "TripleLegendary", 1f)]
    public void OnlyFreshLegendariesCount(string second, string third, bool locked, int count, string trigger, float seconds)
    {
        LoadCatalog();
        var config = _shop.Config;
        Assert.AreEqual(20, config.MaxRerollAttempts);
        Assert.IsTrue(config.IsPlaceholder);
        Assert.AreEqual(1, config.RefreshCost);
        var server = new DelayedShopRepository();
        _snapshot.Slots[0].RelicId = "R17";
        _snapshot.Slots[0].IsLocked = locked;
        var shop = OpenShop(server);
        var slots = new[] { "R17", second, third }.Select((id, i) => new ShopSlotDto
        {
            SlotIndex = i,
            RelicId = id,
            IsLocked = i == 0 && locked,
            IsNewSlot = true
        }).ToArray();
        var result = new ShopResponseDto { NewLegendaryCount = 3 - count, IsTripleLegendary = count != 3 };
        server.Reply.TrySetResult(new RpcResponseDto<ShopResponseDto>
        {
            Success = true,
            Result = result,
            StateChanges = JsonSerializer.SerializeToElement(new { shop = new ShopStateDto { ShopVersion = 8, Slots = slots } })
        });
        string played = null;
        shop.RefreshAsync(7, response =>
        {
            played = ShopRefreshSummary.Trigger(response);
            return UniTask.CompletedTask;
        }).GetAwaiter().GetResult();
        Assert.AreEqual(trigger, played);
        CollectionAssert.AreEqual(locked ? new[] { 1, 2 } : new[] { 0, 1, 2 }, result.RefreshOrder);
        Assert.AreEqual(count == 3 ? 1 : count, ShopEffectView.RevealSoundCount(result, 1f));
        Assert.AreEqual(count, result.NewLegendaryCount);
        Assert.AreEqual(count == 3, result.IsTripleLegendary);
        Assert.AreEqual(seconds, ShopRefreshSummary.Duration(config, result));
        Assert.IsTrue(shop.SetOpen(false));
    }

    [Test]
    public void SecondAcquisitionStopsFirstCodexBeforeSynergyHandoff()
    {
        var playback = new ShopPurchasePlayback();
        var late = new UniTaskCompletionSource();
        var next = new UniTaskCompletionSource();
        var order = new List<string>();
        UniTask Play(string label, UniTask acquire, UniTask synergy)
        {
            UniTask Start(string stage, UniTask wait)
            {
                order.Add(label + stage);
                return wait;
            }
            return playback.PlayAsync(Presentation(), _ => Start(" 유물", acquire),
                _ => Start(" 시너지", synergy), _ => Start(" 도감", UniTask.CompletedTask));
        }

        var first = Play("A", UniTask.CompletedTask, late.Task);
        var second = Play("B", next.Task, UniTask.CompletedTask);
        Assert.Catch<System.OperationCanceledException>(() => first.GetAwaiter().GetResult());
        late.TrySetResult();
        CollectionAssert.AreEqual(new[] { "A 유물", "A 시너지", "B 유물" }, order);
        next.TrySetResult();
        second.GetAwaiter().GetResult();
        CollectionAssert.AreEqual(new[] { "A 유물", "A 시너지", "B 유물", "B 시너지", "B 도감" }, order);
    }

    [Test]
    public void ReplayedEnvelopeDoesNotInterruptPurchaseAndNewVersionCanRepeatContent()
    {
        var version = new RunVersion();
        version.Start("run", 7);
        var playback = new ShopPurchasePlayback();
        var first = new UniTaskCompletionSource();
        int acquisitions = 0;
        int books = 0;
        string Envelope(long saveVersion) => JsonSerializer.Serialize(new
        {
            success = true,
            request_id = System.Guid.NewGuid(),
            save_version = saveVersion,
            result = Presentation()
        });
        UniTask Receive(string json)
        {
            var response = JsonSerializer.Deserialize<RpcResponseDto<ShopResponseDto>>(json);
            // GameRequestManager는 역직렬화한 결과를 전달하기 전에 회차와 저장 버전을 대조한다.
            if (!version.TryAdvance("run", response.SaveVersion))
            {
                return UniTask.CompletedTask;
            }
            return playback.PlayAsync(response.Result, _ => ++acquisitions == 1 ? first.Task : UniTask.CompletedTask,
                _ => UniTask.CompletedTask, _ =>
                {
                    books++;
                    return UniTask.CompletedTask;
                });
        }

        string original = Envelope(8);
        var pending = Receive(original);
        Receive(original).GetAwaiter().GetResult();
        Assert.AreEqual(UniTaskStatus.Pending, pending.Status);
        first.TrySetResult();
        pending.GetAwaiter().GetResult();
        Receive(Envelope(9)).GetAwaiter().GetResult();
        Receive(original).GetAwaiter().GetResult();
        Assert.AreEqual(2, acquisitions);
        Assert.AreEqual(2, books);
    }

    [Test]
    public void CancelDuringAcquisitionReleasesOnlyShopLockAndAllowsNextPurchase()
    {
        var playback = new ShopPurchasePlayback();
        var late = new UniTaskCompletionSource();
        var server = new DelayedShopRepository();
        var shop = OpenShop(server);
        int synergies = 0;
        int books = 0;
        UniTask Play(ShopResponseDto result, UniTask acquire) => playback.PlayAsync(result, _ => acquire,
            _ =>
            {
                synergies++;
                return UniTask.CompletedTask;
            }, _ =>
            {
                books++;
                return UniTask.CompletedTask;
            });
        var action = shop.PurchaseAsync(7, _snapshot.Slots[0], null, result => Play(result, late.Task));
        server.Reply.TrySetResult(new RpcResponseDto<ShopResponseDto>
        {
            Success = true,
            Result = Presentation(),
            StateChanges = JsonSerializer.SerializeToElement(new { shop = _snapshot })
        });
        Assert.AreEqual(ShopState.Animating, shop.State);
        using (_status.LockInput())
        {
            playback.Cancel();
            shop.DetachView();
            Assert.Catch<System.OperationCanceledException>(() => action.GetAwaiter().GetResult());
            Assert.AreEqual(ShopState.Closed, shop.State);
            Assert.IsTrue(_status.IsInputLocked);
        }
        Assert.IsFalse(_status.IsInputLocked);
        Assert.IsFalse(_buffs.IsTimerPaused);
        Play(Presentation(), UniTask.CompletedTask).GetAwaiter().GetResult();
        late.TrySetResult();
        Assert.AreEqual(1, synergies);
        Assert.AreEqual(1, books);
    }

    private static ShopResponseDto Presentation()
    {
        return JsonSerializer.Deserialize<ShopResponseDto>(@"{
            ""relic_id"":""R06"",
            ""synergy"":{""activated"":[{""synergy_id"":""S01"",""tier"":""reactivated_this_run""}]},
            ""codex_events"":[{""registered_ids"":[""R06""]}]}");
    }

    [Test]
    public void PurchaseAwaitsEachPresentation()
    {
        var acquire = new UniTaskCompletionSource();
        var synergy = new UniTaskCompletionSource();
        var codex = new UniTaskCompletionSource();
        var order = new List<string>();
        var result = new ShopResponseDto
        {
            Synergy = new SynergyChangeDto { Activated = new[] { new SynergyActivationDto { SynergyId = "S01" } } },
            CodexEvents = JsonSerializer.SerializeToElement(new[] { new { is_complete = true } })
        };
        UniTask Start(string name, UniTaskCompletionSource stage)
        {
            order.Add(name);
            return stage.Task;
        }

        var task = ShopEffectView.PlayPurchaseAsync(result, _ => Start("유물", acquire),
            _ => Start("시너지", synergy), _ => Start("도감", codex));
        CollectionAssert.AreEqual(new[] { "유물" }, order);
        acquire.TrySetResult();
        CollectionAssert.AreEqual(new[] { "유물", "시너지" }, order);
        synergy.TrySetResult();
        CollectionAssert.AreEqual(new[] { "유물", "시너지", "도감" }, order);
        Assert.AreEqual(UniTaskStatus.Pending, task.Status);
        codex.TrySetResult();
        task.GetAwaiter().GetResult();
    }

    [Test]
    public void EmptyCompletionsAreSkipped()
    {
        var result = new ShopResponseDto { CodexEvents = JsonSerializer.Deserialize<JsonElement>("[]") };
        ShopEffectView.PlayPurchaseAsync(result, _ => UniTask.CompletedTask,
            _ => throw new System.InvalidOperationException(), _ => throw new System.InvalidOperationException())
            .GetAwaiter().GetResult();
    }

    [Test]
    public void LockAndRefreshCountersSurviveReopenWithoutChangingPrice()
    {
        LoadCatalog();
        var currency = new CurrencyManager(_master);
        currency.ApplySnapshot(new CurrencySnapshotDto
        {
            RunStats = new CurrencyRunStatsDto(),
            LifetimeStats = new CurrencyLifetimeStatsDto()
        });
        var relics = new RelicManager(_master, null, _status);
        var shop = new ShopManager(null, _master, _status, currency, relics, null, _buffs);
        _snapshot.Slots[1].IsLocked = true;
        _snapshot.RefreshCount = 12;
        _snapshot.SpentEther = 14;
        shop.Restore(_snapshot);
        Assert.IsTrue(shop.SetOpen(true));
        Assert.IsTrue(shop.SetOpen(false));
        Assert.IsTrue(shop.SetOpen(true));
        var paid = shop.View(15, 0, 0, 0);
        Assert.IsTrue(paid.Cards[1].Slot.IsLocked);
        Assert.AreEqual(12, shop.Snapshot.RefreshCount);
        Assert.AreEqual(14, shop.Snapshot.SpentEther);
        Assert.AreEqual(1, paid.Cost);
        Assert.IsFalse(paid.CanRefresh);
        Assert.AreEqual(1, paid.Cards[0].Missing);
        StringAssert.Contains("<color=#FF6666>1 에테르</color>", paid.Cards[0].Description());
        var next = new ShopStateDto { Slots = _snapshot.Slots, FreeRefreshRemaining = 1 };
        shop.Restore(next);
        var free = shop.View(15, 0, 0, 0);
        Assert.AreEqual(0, free.Cost);
        Assert.IsTrue(free.CanRefresh);
        Assert.IsTrue(shop.SetOpen(false));
    }

    [Test]
    public void InterruptedPurchaseStopsBeforeNextPresentation()
    {
        using var cancel = new System.Threading.CancellationTokenSource();
        var result = new ShopResponseDto { CodexEvents = JsonSerializer.Deserialize<JsonElement>("[{}]") };
        var pending = new UniTaskCompletionSource();
        var task = ShopEffectView.PlayPurchaseAsync(result, _ => pending.Task, null,
            _ => throw new System.InvalidOperationException(), cancel.Token);
        cancel.Cancel();
        pending.TrySetResult();
        Assert.Catch<System.OperationCanceledException>(() => task.GetAwaiter().GetResult());
    }

    [Test]
    public void SaleRefreshAtEtherCapReplacesPurchasedSlotAndKeepsLockedOffer()
    {
        var currency = new CurrencyManager(_master);
        var relics = new RelicManager(_master, null, _status);
        var run = new RunStateManager(currency, new EquipmentManager(_master), relics,
            new SynergyManager(_master, relics), _buffs, _shop);
        _snapshot.Slots[0].IsLocked = true;
        _snapshot.Slots[1].IsPurchased = true;
        _snapshot.HasNew = false;
        var balance = new CurrencySnapshotDto
        {
            Ether = 999,
            RunStats = new CurrencyRunStatsDto(),
            LifetimeStats = new CurrencyLifetimeStatsDto()
        };
        run.Restore(JsonSerializer.SerializeToElement(new { shop = _snapshot, currency = balance }));
        int changes = 0;
        _shop.Changed += () => changes++;
        run.Apply(JsonSerializer.SerializeToElement(new { currency = balance }));
        Assert.AreEqual(0, changes);
        Assert.IsTrue(_shop.Snapshot.Slots[1].IsPurchased);
        var refreshed = new ShopStateDto
        {
            ShopVersion = 8,
            HasNew = true,
            Slots = new[]
            {
                _snapshot.Slots[0],
                new ShopSlotDto { SlotIndex = 1, RelicId = "R04", IsNewSlot = true },
                new ShopSlotDto { SlotIndex = 2, RelicId = "R05", IsNewSlot = true }
            }
        };
        run.Apply(JsonSerializer.SerializeToElement(new { shop = refreshed, currency = balance }));
        Assert.AreEqual(1, changes);
        Assert.AreEqual(999, currency.Balance.Ether);
        Assert.IsTrue(_shop.Snapshot.HasNew);
        Assert.IsTrue(_shop.Snapshot.Slots[0].IsLocked);
        Assert.IsFalse(_shop.Snapshot.Slots[1].IsPurchased);
        CollectionAssert.AreEqual(new[] { "R01", "R04", "R05" }, _shop.Snapshot.Slots.Select(s => s.RelicId));
        Assert.AreEqual(ShopState.Closed, _shop.State);
    }

    [Test]
    public void SafeRefreshSkipsWarningAndDoesNotQueueAnotherClick()
    {
        var server = new DelayedShopRepository();
        var shop = OpenShop(server);
        var open = new OpenShopUseCase(shop);
        var check = new UniTaskCompletionSource<bool?>();
        int checks = 0;
        UniTask<bool?> Check()
        {
            Assert.IsFalse(_status.IsInputLocked);
            checks++;
            return check.Task;
        }

        UniTask<bool> Unexpected() => throw new System.InvalidOperationException();
        var pending = open.ApproveAsync(7, Check, Unexpected);
        Assert.IsFalse(open.CanInteract);
        Assert.IsFalse(open.ApproveAsync(7, Check, Unexpected).GetAwaiter().GetResult());
        Assert.IsNull(shop.RefreshAsync(7, null).GetAwaiter().GetResult());
        check.TrySetResult(false);
        Assert.IsTrue(pending.GetAwaiter().GetResult());
        Assert.AreEqual(1, checks);
        Assert.IsTrue(open.CanInteract);
        Assert.IsTrue(shop.SetOpen(false));
    }

    [Test]
    public void MissingLastChanceResultCancelsWithoutPromptAndAllowsRetry()
    {
        var server = new DelayedShopRepository();
        var shop = OpenShop(server);
        var open = new OpenShopUseCase(shop);
        UniTask<bool> Unexpected() => throw new System.InvalidOperationException();

        var failed = open.ApproveAsync(7, () => UniTask.FromResult<bool?>(null), Unexpected);
        Assert.IsFalse(failed.GetAwaiter().GetResult());
        Assert.AreEqual(0, server.Calls);
        Assert.IsTrue(open.CanInteract);

        var retry = open.ApproveAsync(7, () => UniTask.FromResult<bool?>(false), Unexpected);
        Assert.IsTrue(retry.GetAwaiter().GetResult());
        Assert.IsTrue(shop.SetOpen(false));
        Assert.IsFalse(_buffs.IsTimerPaused);
    }

    [TestCase("confirm", true)]
    [TestCase("cancel", false)]
    [TestCase("restore", false)]
    [TestCase("leave", false)]
    [TestCase("logout", false)]
    [TestCase("away", false)]
    public void LastChanceRequiresConfirmationForCurrentShop(string reason, bool expected)
    {
        var server = new DelayedShopRepository();
        var shop = OpenShop(server);
        var open = new OpenShopUseCase(shop);
        var decision = new UniTaskCompletionSource<bool>();
        string session = "current";
        shop.RequestContext = () => (session, "run");
        var pending = open.ApproveAsync(7, () => UniTask.FromResult<bool?>(true), () => decision.Task);
        Assert.IsTrue(_status.IsInputLocked);
        Assert.IsFalse(shop.SetOpen(false));
        Assert.IsNull(shop.PurchaseAsync(7, _snapshot.Slots[0], null, null).GetAwaiter().GetResult());
        if (reason == "restore")
        {
            shop.Restore(new ShopStateDto { Slots = _snapshot.Slots, ShopVersion = 7 });
        }
        else if (reason == "leave")
        {
            open.DetachView();
        }

        if (reason == "logout")
        {
            session = null;
        }
        if (reason == "away")
        {
            open.CancelApproval();
        }
        decision.TrySetResult(reason != "cancel");
        bool approved = pending.GetAwaiter().GetResult();
        Assert.AreEqual(expected, approved);
        Assert.IsFalse(_status.IsInputLocked);
        if (approved)
        {
            server.Reply.TrySetResult(new RpcResponseDto<ShopResponseDto> { ErrorCode = RpcErrorCode.VersionConflict });
            shop.PurchaseAsync(7, _snapshot.Slots[0], null, null).GetAwaiter().GetResult();
        }

        Assert.AreEqual(expected ? 1 : 0, server.Calls);
        Assert.AreEqual(reason == "leave" ? ShopState.Closed : ShopState.Idle, shop.State);
        open.DetachView();
        Assert.IsFalse(_buffs.IsTimerPaused);
    }

    [Test]
    public void CodexGrowthChangesWeightsWithoutRerollingLockedCards()
    {
        LoadCatalog();
        var currency = new CurrencyManager(_master);
        currency.ApplySnapshot(new CurrencySnapshotDto
        {
            RunStats = new CurrencyRunStatsDto(),
            LifetimeStats = new CurrencyLifetimeStatsDto()
        });
        var relics = new RelicManager(_master, null, _status);
        var book = new CodexManager(_master, null, _buffs, _status, null);
        var shop = new ShopManager(null, _master, _status, currency, relics, null, _buffs, book);
        _snapshot.Slots[1].IsLocked = true;
        shop.Restore(_snapshot);
        var before = shop.View(99, 0, 0, 0);
        var ids = before.Cards.Select(c => c.Slot.RelicId).ToArray();
        Assert.AreEqual(30m, before.Probability.CommonWeight);
        book.Restore(new CodexStateDto
        {
            Entries = System.Array.Empty<CodexEntryDto>(),
            Growth = new CodexGrowthDto { Target = 55, RareBonus = 0.10m, LegendaryBonus = 0.05m }
        });
        var after = shop.View(99, 0, 0, 0);
        Assert.AreEqual(15m, after.Probability.CommonWeight);
        Assert.AreEqual(50m, after.Probability.RareWeight);
        Assert.AreEqual(35m, after.Probability.LegendaryWeight);
        CollectionAssert.AreEqual(ids, after.Cards.Select(c => c.Slot.RelicId));
        Assert.IsTrue(after.Cards[1].Slot.IsLocked);
        Assert.AreEqual(before.Version, after.Version);
    }

    [Test]
    public void SoldOutShopRejectsStaleBuyAndLockUntilNextRun()
    {
        var server = new DelayedShopRepository();
        var shop = OpenShop(server);
        var stale = _snapshot.Slots[0];
        var sold = _snapshot.Slots.Select(s => new ShopSlotDto
        {
            SlotIndex = s.SlotIndex,
            RelicId = s.RelicId,
            IsPurchased = true
        }).ToArray();
        shop.Restore(new ShopStateDto { Slots = sold, ShopVersion = 10, PurchaseCount = 3 });
        Assert.IsTrue(shop.SetOpen(false));
        Assert.IsTrue(shop.SetOpen(true));
        Assert.IsTrue(shop.Snapshot.Slots.All(s => s.IsPurchased));
        Assert.AreEqual(3, shop.Snapshot.PurchaseCount);
        Assert.IsNull(shop.PurchaseAsync(10, stale, null, null).GetAwaiter().GetResult());
        Assert.IsNull(shop.ToggleAsync(10, stale, null).GetAwaiter().GetResult());
        Assert.AreEqual(0, server.Calls);
        shop.SetOpen(false);
        shop.Restore(_snapshot);
        Assert.IsFalse(shop.Snapshot.Slots.Any(s => s.IsPurchased || s.IsLocked));
        Assert.AreEqual(0, shop.Snapshot.PurchaseCount);
    }
}
