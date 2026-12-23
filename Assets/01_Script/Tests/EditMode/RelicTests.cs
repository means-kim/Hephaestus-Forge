using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;

public class RelicTests
{
    private BalanceRuleSet _rules;

    [OneTimeSetUp]
    public void ReadFixture()
    {
        // SQL을 실행하지 않고 최초 버전의 JSON 리터럴을 읽는다.
        string path = Path.Combine(Application.dataPath, "../supabase/migrations/20261222153000_relic_rules.sql");
        var rules = new List<BalanceRuleDto>();
        foreach (string line in File.ReadLines(path))
        {
            var match = Regex.Match(line, @"'relic', '(\w+)', (\d+), '(\{.*\})'");
            if (!match.Success)
            {
                continue;
            }

            rules.Add(new BalanceRuleDto
            {
                SystemType = "relic",
                ContentId = match.Groups[1].Value,
                RuleLevel = int.Parse(match.Groups[2].Value),
                RuleData = JsonSerializer.Deserialize<JsonElement>(match.Groups[3].Value)
            });
        }

        _rules = new BalanceRuleSet("0.1.0", rules);
    }

    [Test]
    public void CatalogMatchesAdr()
    {
        Assert.AreEqual(20, _rules.GetAll("relic", "relics").Count);
        for (int i = 1; i <= 20; i++)
        {
            var item = Relic(i);
            Assert.AreEqual($"R{i:00}", item.RelicId);
            Assert.AreEqual(i <= 9 ? "common" : i <= 16 ? "rare" : "legendary", item.Grade);
            Assert.AreEqual(i <= 9 ? 1 : i <= 16 ? 4 : i == 19 ? 10 : 8, item.Price);
        }

        var effects = _rules.GetAll("relic", "relic_effects").Select(BalanceRuleSet.Read<RelicEffectDto>).ToArray();
        Assert.AreEqual(26, effects.Length);
        CollectionAssert.AreEqual(new[] { "break_rate_add", "cost_increase" },
            effects.Where(e => e.IsNegative).Select(e => e.EffectType));
        CollectionAssert.AreEqual(new[] { "R01", "R06", "R07", "R11", "R15", "R18" },
            effects.Where(e => e.AppliesFinal).Select(e => e.RelicId));
        Assert.AreEqual("R15", effects.Single(e => !e.IsAmplifiable).RelicId);
    }

    [Test]
    public void MoveDoesNotSpendOrGrant()
    {
        var shield = Item(11, 0);
        shield.ConsumedUses = 6;
        var wings = Item(12, 2);
        wings.TriggerProgress = 2;
        wings.FreeStock = 3;
        var slots = Slots(shield, Item(15, 1), wings, Item(19, 4));
        var preview = slots.Move(1, 3, 0);
        Assert.AreEqual(9, preview.Before.Slots[0].MaxUses);
        Assert.AreEqual(3, preview.Before.ProtectionUses);
        Assert.AreEqual(0, preview.After.ProtectionUses);
        Assert.AreEqual(6, preview.After.Slots[0].ConsumedUses);
        Assert.AreEqual(2, preview.After.Slots[1].Interval);
        Assert.AreEqual(2, preview.After.Slots[1].TriggerProgress);
        Assert.AreEqual(3, preview.After.Slots[1].FreeStock);
        Assert.AreEqual(2m, preview.After.Get("periodic_free_enhance_amount"));
        Assert.AreEqual(1.7875m, preview.After.CostMultiplier);
        Assert.AreEqual(6, preview.After.Slots[3].Interval);
        Assert.AreEqual(10, RelicEffectResolver.Round(50 * preview.After.Get("break_replacement")));
        Assert.AreEqual(0, slots.Replace(0, Relic(1), 0).Refund);
        Assert.AreEqual(3, slots.Summary(0).ProtectionUses);
    }

    [Test]
    public void MovingAmplifierShortensPeriodWithoutGrantingStock()
    {
        var wings = Item(12, 0);
        wings.TriggerProgress = 2;
        var slots = Slots(wings, Item(15, 4));
        var move = slots.Move(4, 1, 0);
        Assert.AreEqual(3, move.Before.Slots[0].Interval);
        var after = move.After.Slots[0];
        Assert.AreEqual(2, after.Interval);
        Assert.AreEqual(2, after.TriggerProgress);
        Assert.AreEqual(0, after.FreeStock);
        Assert.IsNull(after.FreeStockOrder);
    }

    [Test]
    public void MoveResponseRestoresDepletedShieldUntilReamplified()
    {
        var response = JsonSerializer.Deserialize<RpcResponseDto<MoveRelicResponseDto>>(
            @"{""success"":true,""result"":{""from_slot"":1,""to_slot"":3,""is_swapped"":false},
                ""state_changes"":{""relics"":[
                    {""slot_index"":0,""relic_id"":""R11"",""consumed_uses"":6,""max_uses"":5,""multiplier"":1},
                    {""slot_index"":3,""relic_id"":""R15"",""multiplier"":1}]}}");
        Assert.IsTrue(response.Success);
        Assert.IsFalse(response.Result.IsSwapped);
        Assert.AreEqual(1, response.Result.FromSlot);
        Assert.AreEqual(3, response.Result.ToSlot);
        var changes = response.StateChanges.Deserialize<RelicChangesDto>();
        var move = Slots(changes.Relics).Move(response.Result.ToSlot, response.Result.FromSlot, 0);
        Assert.AreEqual(0, move.Before.ProtectionUses);
        Assert.AreEqual(3, move.After.ProtectionUses);
        Assert.AreEqual(6, move.After.Slots[0].ConsumedUses);
        Assert.AreEqual(5, changes.Relics[0].MaxUses);
    }

    [Test]
    public void SwapClampsAndReplacementInitializesOnlyNewCharges()
    {
        var heart = Item(18, 0);
        heart.CurrentCharges = 5;
        var slots = Slots(heart, Item(15, 1), Item(1, 4));
        var swap = slots.Move(0, 4, 0);
        Assert.AreEqual(3, swap.After.Slots[2].CurrentCharges);
        Assert.AreEqual(5, heart.CurrentCharges);
        Assert.AreEqual(0.0875m, swap.After.SuccessAdd);
        var replace = slots.Replace(0, Relic(19), 0);
        Assert.AreEqual(2, replace.After.Slots[0].CurrentCharges);
        Assert.AreEqual(4, replace.Refund);
        Assert.AreEqual(2, slots.FirstEmpty);
    }

    [Test]
    public void GrowthAndRefundUseDifferentBases()
    {
        var growth = Item(7, 0);
        growth.GrowthCount = 14;
        var shield = Item(11, 2);
        shield.ConsumedUses = 2;
        var slots = Slots(growth, Item(15, 1), shield);
        var preview = slots.Replace(0, Relic(1), 0);
        Assert.AreEqual(0.035m, preview.LostGrowthBonus);
        Assert.AreEqual(0.0875m, preview.After.SuccessAdd);
        Assert.AreEqual(0, preview.After.Slots[0].GrowthCount);
        Assert.AreEqual(14, growth.GrowthCount);
        Assert.AreEqual(1, slots.Replace(2, Relic(1), 0).Refund);
        Assert.AreEqual(0, slots.Replace(0, Relic(1), 0).Refund);
    }

    [Test]
    public void RefundUsesPaidPriceAndBaseLimitWhileAmplified()
    {
        var shield = Item(11, 2);
        shield.ConsumedUses = 3;
        shield.PurchasePrice = 7;
        var wings = Item(12, 0);
        wings.FreeStock = 2;
        wings.FreeStockOrder = 1;
        wings.TriggerProgress = 1;
        var slots = Slots(wings, Item(15, 1), shield);
        var preview = slots.Replace(2, Relic(1), 0);
        Assert.AreEqual(9, preview.Removed.MaxUses);
        Assert.AreEqual(1, preview.Refund);
        var replaceWings = slots.Replace(0, Relic(4), 0);
        Assert.AreEqual(2, replaceWings.Refund);
        Assert.AreEqual(2, replaceWings.Removed.FreeStock);
        Assert.AreEqual(0, replaceWings.After.Slots[0].FreeStock);
        Assert.IsNull(replaceWings.After.Slots[0].FreeStockOrder);
        Assert.AreEqual(0, replaceWings.After.Slots[0].TriggerProgress);
    }

    [Test]
    public void ComboAndNegativeEffectUseCurrentPlacement()
    {
        var slots = Slots(Item(17, 0), Item(15, 1), Item(20, 2));
        Assert.AreEqual(18, slots.Summary(9).AdditionalLevel);
        Assert.AreEqual(29, slots.Summary(10).AdditionalLevel);
        Assert.AreEqual(0.875m, slots.Summary(20).GreatSuccessAdd);
        Assert.AreEqual(0.13125m, slots.Summary(10).Get("break_rate_add"));
    }

    [Test]
    public void ReloadPreservesChargesAndFreeStock()
    {
        var changes = JsonSerializer.Deserialize<RelicChangesDto>(
            @"{""relics"":[{""slot_index"":0,""relic_id"":""R18"",""current_charges"":0},
                {""slot_index"":1,""relic_id"":""R15""},
                {""slot_index"":2,""relic_id"":""R12"",""free_stock"":2,""free_stock_order"":9,""trigger_progress"":1}],
                ""enhance"":{""cost"":50}}");
        var manager = new RelicManager(null, null, null);
        manager.Apply(changes);
        Assert.AreEqual(50, manager.EnhancePreview.GetProperty("cost").GetInt32());
        var summary = Slots(changes.Relics).Summary(0);
        Assert.AreEqual(0, summary.Slots[0].CurrentCharges);
        Assert.AreEqual(5, summary.Slots[0].MaxCharges);
        Assert.AreEqual(2, summary.Slots[2].FreeStock);
        Assert.AreEqual(9, summary.Slots[2].FreeStockOrder);
        Assert.AreEqual(1, summary.Slots[2].TriggerProgress);
    }

    [Test]
    public void SaleAndCostsKeepSeparateFactors()
    {
        var sale = Slots(Item(3, 0), Item(9, 1), Item(15, 2), Item(13, 3)).Summary(0);
        Assert.AreEqual(2.890625m, sale.SaleMultiplier);
        Assert.AreEqual(0.35m, sale.Get("sale_extra_chance"));
        Assert.AreEqual(0.875m, sale.Get("sale_extra_chance_amount"));
        Assert.AreEqual(4, sale.Get("extra_ether"));
        var costs = Slots(Item(2, 0), Item(19, 1), Item(15, 2), Item(16, 3)).Summary(0);
        Assert.AreEqual(0.85m * 1.7875m, costs.CostMultiplier);
        Assert.AreEqual(1m, costs.Get("drop_protection_chance"));
    }

    [Test]
    public void RejectInvalidSlots()
    {
        Assert.Throws<ArgumentException>(() => Slots(Item(1, 0), Item(1, 1)));
        Assert.Throws<ArgumentException>(() => Slots(Item(1, 0), Item(2, 0)));
        Assert.Throws<ArgumentOutOfRangeException>(() => Slots(Item(1, 5)));
        Assert.Throws<ArgumentException>(() => Slots(Item(1, 0)).Move(1, 2, 0));
    }

    [TestCase(true)]
    [TestCase(false)]
    public void MoveAppliesLayoutAndPreviewOnlyOnSuccess(bool success)
    {
        var master = new MasterDataManager(null, null, null);
        typeof(MasterDataManager).GetProperty(nameof(MasterDataManager.Rules)).SetValue(master, _rules);
        var status = new RequestStatusManager();
        var manager = new Moves(master, status);
        var move = new MoveRelicUseCase(manager);
        manager.Apply(new RelicChangesDto
        {
            Relics = new[] { Item(2, 0), Item(15, 1) },
            Enhance = JsonSerializer.SerializeToElement(new { preview = new { cost = 7 } })
        });
        using (status.LockInput())
        {
            Assert.IsNull(move.ExecuteAsync(1, 3).GetAwaiter().GetResult());
        }
        Assert.IsNull(move.ExecuteAsync(1, 1).GetAwaiter().GetResult());
        Assert.IsNull(move.ExecuteAsync(2, 3).GetAwaiter().GetResult());
        Assert.IsNull(move.ExecuteAsync(1, 5).GetAwaiter().GetResult());
        Assert.AreEqual(0, manager.Calls);
        manager.Reply = new RpcResponseDto<MoveRelicResponseDto>
        {
            Success = success,
            StateChanges = JsonSerializer.SerializeToElement(new RelicChangesDto
            {
                Relics = new[] { Item(2, 0), Item(15, 3) },
                Enhance = JsonSerializer.SerializeToElement(new { preview = new { cost = 9 } })
            })
        };
        Assert.AreEqual(success, move.ExecuteAsync(1, 3).GetAwaiter().GetResult().Success);
        Assert.AreEqual(1, manager.Calls);
        Assert.AreEqual(success ? 3 : 1, manager.GetSlots().Summary(0).Slots.Single(i => i.RelicId == "R15").SlotIndex);
        Assert.AreEqual(success ? 9 : 7, manager.EnhancePreview.GetProperty("preview").GetProperty("cost").GetInt32());
    }

    [TestCase(false)]
    [TestCase(true)]
    [TestCase(false, "logout")]
    [TestCase(false, "account")]
    [TestCase(false, "next")]
    public void MoveReplyCannotOverwriteRestoredReplacement(bool reconnected, string transition = null)
    {
        var master = new MasterDataManager(null, null, null);
        typeof(MasterDataManager).GetProperty(nameof(MasterDataManager.Rules)).SetValue(master, _rules);
        var status = new RequestStatusManager();
        var waiting = new UniTaskCompletionSource<RpcResponseDto<MoveRelicResponseDto>>();
        var relics = new Moves(master, status) { Pending = waiting };
        var context = ("session", "run");
        relics.RequestContext = () => context;
        var run = new RunStateManager(new CurrencyManager(master), new EquipmentManager(master), relics,
            new SynergyManager(master, relics), new BuffManager(status, new BuffTimer(() => 0)), null);
        relics.Apply(new RelicChangesDto { Relics = new[] { Item(2, 0), Item(15, 1) } });
        var task = new MoveRelicUseCase(relics).ExecuteAsync(1, 3);
        var reply = JsonSerializer.Deserialize<RpcResponseDto<MoveRelicResponseDto>>(@"{
            ""success"":true,""result"":{""from_slot"":1,""to_slot"":3,""is_swapped"":false},
            ""state_changes"":{""relics"":[{""relic_id"":""R02"",""slot_index"":0,""multiplier"":1},
                {""relic_id"":""R15"",""slot_index"":3,""multiplier"":1}],
                ""enhance"":{""combo"":2,""target_level"":15,""preview"":{""cost"":85,""is_free"":false}}}}");
        if (reconnected)
        {
            run.Restore(JsonSerializer.Deserialize<JsonElement>(@"{
                ""relics"":[{""relic_id"":""R02"",""slot_index"":0,""multiplier"":1},
                    {""relic_id"":""R06"",""slot_index"":3,""multiplier"":1}],
                ""enhance"":{""combo"":0,""target_level"":15,""preview"":{""cost"":170,""is_free"":false}}}"));
        }
        context = transition switch
        {
            "logout" => (null, null),
            "account" => ("other", "run"),
            "next" => ("session", "next"),
            _ => context
        };
        waiting.TrySetResult(reply);
        var result = task.GetAwaiter().GetResult();
        if (transition != null)
        {
            Assert.IsNull(result);
            CollectionAssert.AreEqual(new[] { "R02", "R15" }, relics.GetEquippedIds());
            Assert.AreEqual(JsonValueKind.Undefined, relics.EnhancePreview.ValueKind);
            return;
        }
        Assert.AreEqual(reconnected ? 170 : 85, relics.EnhancePreview.GetProperty("preview").GetProperty("cost").GetInt32());
        CollectionAssert.AreEqual(new[] { "R02", reconnected ? "R06" : "R15" }, relics.GetEquippedIds());
        Assert.AreEqual(reconnected, result == null);
    }

    private sealed class Moves : RelicManager
    {
        public Moves(MasterDataManager master, RequestStatusManager status) : base(master, null, status) { }

        public int Calls { get; private set; }
        public UniTaskCompletionSource<RpcResponseDto<MoveRelicResponseDto>> Pending { get; set; }
        public RpcResponseDto<MoveRelicResponseDto> Reply { get; set; }

        protected override UniTask<RpcResponseDto<MoveRelicResponseDto>> SendMoveAsync(int from, int to)
        {
            Calls++;
            return Pending?.Task ?? UniTask.FromResult(Reply);
        }
    }

    private RelicDto Relic(int number)
    {
        return _rules.Get<RelicDto>("relic", "relics", number);
    }

    private UserRelicDto Item(int number, int slot)
    {
        var relic = Relic(number);
        return new UserRelicDto { RelicId = relic.RelicId, PurchasePrice = relic.Price, SlotIndex = slot };
    }

    private RelicSlots Slots(params UserRelicDto[] items)
    {
        return new RelicSlots(items, _rules);
    }
}
