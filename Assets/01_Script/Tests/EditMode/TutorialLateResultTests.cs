using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using Cysharp.Threading.Tasks;
using NUnit.Framework;

// 강화 연출 중 회차를 나간 뒤 늦게 공개된 결과가 회차 밖이나 다음 진입의 안내로 남지 않는지 본다.
public class TutorialLateResultTests
{
    private readonly Guid _active = Guid.NewGuid();
    private RunManager _runs;
    private RunStateManager _state;
    private EnhanceManager _enhance;
    private EquipmentManager _equipment;
    private PlayEnhanceEffectUseCase _play;
    private TutorialManager _tutorial;
    private Server _server;
    private Saves _saves;

    [SetUp]
    public void SetUp()
    {
        MasterDataManager master = EquipmentTestData.CreateMasterData();
        var rules = new[] { EquipmentConfigDto.ContentId, EquipmentDefinitionDto.ContentId, EquipmentGradeDto.ContentId }
            .SelectMany(key => master.Rules.GetAll(EquipmentConfigDto.SystemType, key)).ToList();
        rules.Add(Rule("equipment", "storage_config", new { slot_count = 5 }));
        rules.Add(Rule("relic", "relic_config", new { slot_count = 5 }));
        rules.Add(Rule("relic", "relic_effects", new { relic_id = "R01" }));
        rules.Add(Rule("sell", "sell_config", new { max_sell_level = 99 }));
        rules.Add(Rule("shop", "shop_config", new { slot_count = 3, max_locked_count = 1 }));
        rules.Add(Rule("currency", "currency_config", new CurrencyConfigDto { MaxGold = 9999, MaxEther = 999 }));
        rules.Add(Rule("enhancement", "enhance_config", new { min_target_level = 1, max_target_level = 99 }));
        rules.Add(Rule("enhancement", "enhance_combo_tiers", new { min_combo = 0, tier = 0 }));
        typeof(MasterDataManager).GetProperty(nameof(MasterDataManager.Rules)).GetSetMethod(true)
            .Invoke(master, new object[] { new BalanceRuleSet("test", rules) });

        var status = new RequestStatusManager();
        var buffs = new BuffManager(status, new BuffTimer(() => 0));
        var currency = new CurrencyManager(master);
        _equipment = new EquipmentManager(master);
        var relics = new RelicManager(master, null, status);
        var synergy = new SynergyManager(master, relics);
        var shop = new ShopManager(null, master, status, currency, relics, synergy, buffs);
        _state = new RunStateManager(currency, _equipment, relics, synergy, buffs, shop);
        var version = new RunVersion();
        var requests = new GameRequestManager(null, null, null, version);
        var sell = new SellManager(null, master, status, currency, _equipment, relics, buffs, shop, _state);
        _server = new Server();
        _enhance = new EnhanceManager(
            _server, master, requests, status, currency, _equipment, buffs, sell, _state, () => 0);
        _saves = new Saves { Snapshot = Snapshot(_active) };
        _runs = new RunManager(_saves, version, master, requests, status, buffs, _enhance, _state);

        // GameInstaller와 같은 순서로 연결한다.
        _tutorial = new TutorialManager(buffs, master);
        _state.Restored += _tutorial.Restore;
        _runs.Left += _tutorial.Leave;
        var equipmentEffect = new PlayEquipmentEffectUseCase(_equipment);
        var show = new ShowCurrencyChangesUseCase(currency);
        var sale = new PlaySaleEffectUseCase(sell, show, equipmentEffect);
        _play = new PlayEnhanceEffectUseCase(_enhance, currency, sell, show, equipmentEffect, sale);
        new WatchTutorialUseCase(new TutorialUseCase(_tutorial, status), _play, sale);
        _runs.ResumeAsync().GetAwaiter().GetResult();
    }

    [TestCase("stay", "T03")]
    [TestCase("leave", "")]
    [TestCase("resume", "")]
    [TestCase("sync", "T03")]
    public void NormalResultFollowsItsOwnEntry(string action, string expected)
    {
        var strike = new UniTaskCompletionSource();
        _server.Reply = Success(1);
        _enhance.EnhanceAsync(null, plan => Strike(plan, strike), _play.RevealAsync).GetAwaiter().GetResult();
        Assert.AreEqual("", Pending());
        Act(action);
        strike.TrySetResult();
        AssertPending(action, expected);
    }

    // 특수 연출 중 다시 맞추면 타격 신호 없이 결과만 공개된다.
    [TestCase("stay", "T03")]
    [TestCase("leave", "")]
    [TestCase("resume", "")]
    [TestCase("sync", "T03")]
    public void SpecialResultFollowsItsOwnEntry(string action, string expected)
    {
        var special = new UniTaskCompletionSource();
        _play.SpecialRequested += _ => special.Task;
        _server.Reply = Success(9);
        _server.Reply.Result.Special = new EnhanceSpecialDto { IsPreStrike = true, Boundaries = new[] { 10 } };
        bool isSkipped = action is "resume" or "sync";
        UniTask attempt = _enhance.EnhanceAsync(
            null, plan => isSkipped ? _play.StrikeAsync(plan) : StrikeAfter(plan, special), _play.RevealAsync).AsUniTask();
        Act(action);
        special.TrySetResult();
        attempt.GetAwaiter().GetResult();
        AssertPending(action, expected);
    }

    // 자동 판매 안내는 결과 공개보다 늦게 온다.
    [TestCase("stay", "T03,T07")]
    [TestCase("leave", "")]
    [TestCase("resume", "")]
    public void AutoSaleFollowsItsOwnEntry(string action, string expected)
    {
        var effect = new UniTaskCompletionSource();
        _play.BuffRequested += _ => effect.Task;
        _server.Reply = Success(1);
        _server.Reply.Result.AutoAction = new EnhanceAutoActionDto
        {
            Type = "sold",
            Sale = new SellResponseDto { SaleType = "auto", TotalEther = 1 }
        };
        UniTask attempt = _enhance.EnhanceAsync(
            null, plan => Strike(plan, null), _play.RevealAsync).AsUniTask();
        Assert.AreEqual("T03", Pending());
        Act(action);
        effect.TrySetResult();
        attempt.GetAwaiter().GetResult();
        AssertPending(action, expected);
    }

    // 계정에 저장된 미확인 안내는 그대로 이어지고 새 진입의 결과도 정상으로 받는다.
    [Test]
    public void SavedGuidesAndNextResultSurviveLateResult()
    {
        var late = new UniTaskCompletionSource();
        _server.Reply = Success(1);
        _enhance.EnhanceAsync(null, plan => Strike(plan, late), _play.RevealAsync).GetAwaiter().GetResult();
        _runs.Leave();
        _saves.Snapshot = Snapshot(_active, "T04", "T14");
        _runs.ResumeAsync().GetAwaiter().GetResult();
        late.TrySetResult();
        Assert.IsNull(_tutorial.Changes(out _));

        _enhance.EnhanceAsync(null, plan => Strike(plan, null), _play.RevealAsync).GetAwaiter().GetResult();
        Assert.AreEqual("T03,T04,T14", Pending());
        Assert.AreEqual(_active, _equipment.Active.InstanceId);
    }

    private void Act(string action)
    {
        if (action is "leave" or "resume")
        {
            _runs.Leave();
        }
        if (action == "resume")
        {
            _runs.ResumeAsync().GetAwaiter().GetResult();
        }
        if (action == "sync")
        {
            _state.Restore(_saves.Snapshot);
        }
    }

    // 회차 밖에 쌓인 안내는 다음 회차에 들어가야 드러난다.
    private void AssertPending(string action, string expected)
    {
        if (action == "leave")
        {
            _saves.RunId = "next";
            _saves.Snapshot = Snapshot(Guid.NewGuid());
            _runs.ResumeAsync().GetAwaiter().GetResult();
        }
        string queued = null;
        _tutorial.Queued += ids => queued = string.Join(",", ids);
        _tutorial.Load(new TutorialHistoryDto { FirstCompleted = true });
        Assert.AreEqual(expected, queued);
    }

    private string Pending() => string.Join(",", _tutorial.Changes(out _)?.Pending ?? new string[0]);

    private async UniTask StrikeAfter(EnhancePresentationPlan plan, UniTaskCompletionSource special)
    {
        Raise(nameof(PlayEnhanceEffectUseCase.SpecialRequested), plan.AttemptBoundary);
        await special.Task;
        Raise(nameof(PlayEnhanceEffectUseCase.StrikeRequested), plan);
    }

    // 실제 타격과 같은 신호를 보내고 망치 시간만 시험이 정한다.
    private UniTask Strike(EnhancePresentationPlan plan, UniTaskCompletionSource wait)
    {
        Raise(nameof(PlayEnhanceEffectUseCase.StrikeRequested), plan);
        return wait?.Task ?? UniTask.CompletedTask;
    }

    private void Raise(string name, object value)
    {
        var field = typeof(PlayEnhanceEffectUseCase).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
        ((Delegate)field.GetValue(_play))?.DynamicInvoke(value);
    }

    private RpcResponseDto<EnhanceResultDto> Success(int level) => new()
    {
        Success = true,
        StateChanges = JsonSerializer.SerializeToElement(Changes(_active, level + 1)),
        Result = new EnhanceResultDto
        {
            EquipmentId = _active,
            LevelBefore = level,
            // 단계 안내(T02)와 섞이지 않게 결과 단계는 낮게 둔다.
            LevelAfter = Math.Min(level + 1, 4),
            InitialResult = "success",
            Evolution = new EnhanceEvolutionDto { FirstReachedIndices = Array.Empty<int>() },
            Special = new EnhanceSpecialDto { Boundaries = Array.Empty<int>() },
            CodexEvents = new[] { new CodexEventDto { RegisteredIds = new[] { "equipment_01" } } }
        }
    };

    private static JsonElement Snapshot(Guid id, params string[] pending)
    {
        var changes = Changes(id, 1);
        changes["tutorial"] = new { first_completed = true, completed = new string[0], pending, skipped = false };
        return JsonSerializer.SerializeToElement(changes);
    }

    private static Dictionary<string, object> Changes(Guid id, int level) => new()
    {
        ["active_equipment"] = new EquipmentInstanceDto { InstanceId = id, CurrentLevel = level },
        ["storage"] = new EquipmentInstanceDto[5],
        ["currency"] = new { gold = 1000, ether = 1, run_stats = new { }, lifetime_stats = new { } },
        ["synergy"] = new { pending = Array.Empty<object>() },
        ["enhance"] = new
        {
            combo = 0,
            target_level = 99,
            preview = new { cost = 0, is_free = false, is_affordable = true }
        }
    };

    private static BalanceRuleDto Rule(string system, string key, object data) => new()
    {
        SystemType = system,
        ContentId = key,
        RuleData = JsonSerializer.SerializeToElement(data)
    };

    private class Server : EnhanceRepository
    {
        public Server() : base(null)
        {
        }

        public RpcResponseDto<EnhanceResultDto> Reply { get; set; }

        public override UniTask<RpcResponseDto<EnhanceResultDto>> EnhanceAsync(
            Guid equipmentId, BuffTimerSampleDto buffTimer, PlayTimeDto playTime) => UniTask.FromResult(Reply);
    }

    private class Saves : RunRepository
    {
        public Saves() : base(null)
        {
        }

        public string RunId { get; set; } = "run";
        public JsonElement Snapshot { get; set; }

        public override UniTask<RpcResponseDto<RunEntryDto>> LoadAsync(string mode, string executionId)
        {
            return UniTask.FromResult(new RpcResponseDto<RunEntryDto>
            {
                Success = true,
                SaveVersion = 1,
                Result = new RunEntryDto
                {
                    Run = new RunSummaryDto { RunId = RunId, Status = "in_progress", BalanceVersionId = "test" }
                },
                StateChanges = Snapshot
            });
        }
    }
}
