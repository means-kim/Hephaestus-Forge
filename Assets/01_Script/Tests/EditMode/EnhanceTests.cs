using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public class EnhanceTests
{
    private static readonly Guid ActiveId = Guid.NewGuid();
    private static readonly EnhanceConfigDto Config = new() { MinTargetLevel = 1, MaxTargetLevel = 99, InputCooldown = 0.2f };

    private double _nowMs;
    private CurrencyManager _currencyManager;
    private EquipmentManager _equipmentManager;
    private BuffManager _buffManager;
    private RequestStatusManager _status;
    private SellManager _sellManager;
    private FakeRepository _repository;
    private EnhanceManager _enhanceManager;
    private RunStateManager _runState;

    [SetUp]
    public void SetUp()
    {
        _nowMs = 0;
        MasterDataManager masterData = CreateMasterData();
        _status = new RequestStatusManager();
        _currencyManager = new CurrencyManager(masterData);
        _equipmentManager = new EquipmentManager(masterData);
        var relics = new RelicManager(masterData, null, _status);
        var synergy = new SynergyManager(masterData, relics);
        _buffManager = new BuffManager(_status, new BuffTimer(() => _nowMs));
        var shop = new ShopManager(null, masterData, _status, _currencyManager, relics, synergy, _buffManager);
        _runState = new RunStateManager(_currencyManager, _equipmentManager, relics, synergy, _buffManager, shop);
        _sellManager = new SellManager(
            null, masterData, _status, _currencyManager, _equipmentManager, relics, _buffManager, shop, _runState);
        _repository = new FakeRepository();
        _enhanceManager = new EnhanceManager(
            _repository, masterData, new GameRequestManager(null, null, null, null), _status, _currencyManager,
            _equipmentManager, _buffManager, _sellManager, _runState, () => _nowMs);
        _runState.Apply(Parse(EquipmentState(10)));
        _enhanceManager.ApplyStateChanges(Parse(EnhanceChange(3, true)));
    }

    [Test]
    public void 접수_후_200ms와_응답_중_늦은_시점에_다음_입력을_받는다()
    {
        Assert.That(EnhanceCooldownPolicy.GetRemainingMs(1000, 0.2f, 1100), Is.EqualTo(100).Within(0.01));
        Assert.That(EnhanceCooldownPolicy.GetRemainingMs(1000, 0.2f, 1199), Is.EqualTo(1));
        Assert.That(EnhanceCooldownPolicy.GetRemainingMs(1000, 0.2f, 1200), Is.Zero);
        Assert.That(EnhanceCooldownPolicy.GetRemainingMs(1000, 0.2f, 1300), Is.Zero);
    }

    [TestCase(EnhanceState.Idle, false, true, EnhanceBlock.None)]
    [TestCase(EnhanceState.Idle, false, false, EnhanceBlock.InsufficientGold)]
    [TestCase(EnhanceState.Idle, true, false, EnhanceBlock.Unavailable)]
    [TestCase(EnhanceState.Requesting, false, true, EnhanceBlock.Unavailable)]
    [TestCase(EnhanceState.Cooldown, false, false, EnhanceBlock.Unavailable)]
    [TestCase(EnhanceState.TargetReached, false, true, EnhanceBlock.Unavailable)]
    public void 대기_중이거나_막혔으면_입력을_버리고_골드_부족은_구분한다(
        EnhanceState state, bool isBlocked, bool isAffordable, EnhanceBlock expected)
    {
        var preview = new EnhancePreviewDto { IsAffordable = isAffordable };
        Assert.That(EnhanceGate.Judge(state, EnhanceState.Idle, preview, isBlocked), Is.EqualTo(expected));
    }

    [Test]
    public void BlockedInputDoesNotShowShortageUntilPopupCloses()
    {
        // ENH-EX-04·07, ENH-TC-31
        _enhanceManager.ApplyStateChanges(Parse(EnhanceChange(3, false)));
        var changes = new ShowCurrencyChangesUseCase(_currencyManager);
        var notices = new List<CurrencyNoticeType>();
        changes.NoticeRequested += notice => notices.Add(notice.Type);
        var enhance = new EnhanceUseCase(_enhanceManager, null, null, changes);
        using (_status.LockInput())
        {
            enhance.ExecuteAsync().GetAwaiter().GetResult();
            Assert.IsEmpty(notices);
        }
        enhance.ExecuteAsync().GetAwaiter().GetResult();
        Assert.That(notices, Is.EqualTo(new[] { CurrencyNoticeType.GoldInsufficient }));
        Assert.AreEqual(EnhanceState.Idle, _enhanceManager.State);
    }

    [Test]
    public void PopupBlocksEnhancementWithoutResettingComboAfterLongIdle()
    {
        // ENH-EX-07, ENH-TC-54·55
        var display = new GetEnhanceDisplayUseCase(_enhanceManager);
        using (_status.LockInput())
        {
            _nowMs += 3600000;
            Assert.AreEqual(EnhanceBlock.Unavailable, _enhanceManager.Judge(false));
            Assert.AreEqual("3 COMBO", EnhanceText.GetCombo(display.Execute().Combo));
        }
        Assert.AreEqual(EnhanceBlock.None, _enhanceManager.Judge(false));
        Assert.AreEqual("3 COMBO", EnhanceText.GetCombo(display.Execute().Combo));
    }

    [TestCase(10, false)]
    [TestCase(99, true)]
    public void 목표_창이_열린_동안에는_강화와_최종_도전을_받지_않는다(int level, bool isFinal)
    {
        // ENH-EX-07, ENH-TC-08
        _runState.Apply(Parse(EquipmentState(level)));
        string paused = isFinal ? $"\"{ActiveId}\"" : "null";
        _enhanceManager.ApplyStateChanges(Parse($@"{{""enhance"":{{""combo"":0,""target_level"":15,
            ""paused_equipment_id"":{paused},""preview"":{{""is_affordable"":true,""probabilities"":{{}},""steps"":[]}}}}}}"));
        var target = new SetEnhanceTargetUseCase(_enhanceManager);
        Assert.AreEqual(EnhanceBlock.None, _enhanceManager.Judge(isFinal));

        target.SetOpen(true);
        Assert.AreEqual(EnhanceBlock.Unavailable, _enhanceManager.Judge(isFinal));
        Assert.IsTrue(target.CanSave);

        target.SetOpen(false);
        Assert.AreEqual(EnhanceBlock.None, _enhanceManager.Judge(isFinal));
    }

    [Test]
    public void 미리보기가_없으면_강화하지_않는다()
    {
        Assert.That(EnhanceGate.Judge(EnhanceState.Idle, EnhanceState.Idle, null, false), Is.EqualTo(EnhanceBlock.Unavailable));
    }

    [Test]
    public void 진행_중이_아니면_장비로_상태를_정한다()
    {
        var machine = new EnhanceStateMachine();
        EquipmentInstance paused = Equipment(99);

        Assert.That(machine.GetState(null, null), Is.EqualTo(EnhanceState.Idle));
        Assert.That(machine.GetState(Equipment(98), null), Is.EqualTo(EnhanceState.Idle));
        Assert.That(machine.GetState(paused, paused.InstanceId), Is.EqualTo(EnhanceState.TargetReached));
        Assert.That(machine.GetState(Equipment(10), paused.InstanceId), Is.EqualTo(EnhanceState.Idle));
        Assert.That(machine.GetState(Equipment(100), null), Is.EqualTo(EnhanceState.Cleared));
        machine.Enter(EnhanceState.Requesting);
        Assert.That(machine.GetState(paused, paused.InstanceId), Is.EqualTo(EnhanceState.Requesting));
        Assert.Throws<InvalidOperationException>(() => machine.Enter(EnhanceState.Requesting));
    }

    [TestCase(0, 0)]
    [TestCase(2, 0)]
    [TestCase(3, 1)]
    [TestCase(9, 3)]
    [TestCase(25, 4)]
    public void 콤보로_연출_단계를_정한다(int combo, int expected)
    {
        Assert.That(ComboTier.Get(CreateTiers(), combo), Is.EqualTo(expected));
    }

    [Test]
    public void 목표_범위를_검사하고_만석이면_자동_판매를_안내한다()
    {
        EquipmentInstance[] full = Enumerable.Range(0, 5).Select(_ => Equipment(10)).ToArray();

        Assert.That(new[] { 0, 1, 99, 100 }.Select(level => TargetLevelRule.IsValid(Config, level)),
            Is.EqualTo(new[] { false, true, true, false }));
        Assert.That(TargetLevelRule.WarnsAutoSale(Config, 15, full), Is.True);
        Assert.That(TargetLevelRule.WarnsAutoSale(Config, 99, full), Is.False);
        Assert.That(TargetLevelRule.WarnsAutoSale(Config, 15, new[] { full[0], null }), Is.False);
    }

    [Test]
    public void 상세_확률은_첫째_자리로_반올림하고_B02가_끝나면_제외_확률을_쓴다()
    {
        var preview = new EnhancePreviewDto
        {
            Probabilities = new EnhanceRatesDto { Success = 0.6525m },
            Steps = new[] { new EnhanceStepDto { Stage = "base", Success = 0.6m } },
            WithoutTimed = new EnhanceOddsDto
            {
                Probabilities = new EnhanceRatesDto { Success = 0.6m },
                Steps = Array.Empty<EnhanceStepDto>()
            }
        };

        var breakdown = new ProbabilityBreakdown(preview, false);

        Assert.That(breakdown.Final.Success, Is.EqualTo(65.3m));
        Assert.That(breakdown.Rows.Select(row => row.Stage), Is.EqualTo(new[] { "base", "final" }));
        Assert.That(new ProbabilityBreakdown(preview, true).Final.Success, Is.EqualTo(60m));
    }

    [Test]
    public void 일반_결과는_입력을_막지_않는다()
    {
        EnhancePresentationPlan plan = Plan(Result("success", 10, 11));

        Assert.That(plan.ResultType, Is.EqualTo(EnhanceResultType.Success));
        Assert.That(plan.IsBlocking, Is.False);
    }

    [Test]
    public void 처음_도달한_외형은_진화_연출로_막는다()
    {
        EnhanceResultDto result = Result("success", 14, 15);
        result.Evolution.FirstReachedIndices = new[] { 3 };

        EnhancePresentationPlan plan = Plan(result);

        Assert.That(plan.EquipmentEffect, Is.EqualTo(EquipmentEffect.Evolution));
        Assert.That(plan.IsSpecial, Is.True);
    }

    [TestCase(true)]
    [TestCase(false)]
    public void 특수_구간은_도전하면_타격_전에_뛰어넘으면_결과에서_재생한다(bool isPreStrike)
    {
        EnhanceResultDto result = Result("great_success", isPreStrike ? 9 : 8, 11);
        result.Evolution.FirstReachedIndices = new[] { 2 };
        result.Special = new EnhanceSpecialDto { Boundaries = new[] { 10 }, IsPreStrike = isPreStrike };

        EnhancePresentationPlan plan = Plan(result);

        Assert.That(plan.HasSpecialBeforeStrike, Is.EqualTo(isPreStrike));
        Assert.That(plan.HasSpecialOnReveal, Is.EqualTo(!isPreStrike));
        Assert.That(plan.EquipmentEffect, Is.EqualTo(EquipmentEffect.None));
    }

    [TestCase(49, 70, true, new[] { 50, 60, 70 }, new[] { 50, 70 })]
    [TestCase(49, 50, true, new[] { 50 }, new[] { 50 })]
    [TestCase(49, 49, true, new[] { 50 }, new[] { 50 })]
    [TestCase(48, 70, false, new[] { 50, 60, 70 }, new[] { 70 })]
    public void 뛰어넘은_10단위는_타격_전에_알리지_않고_결과와_함께_보여_준다(
        int before, int after, bool isPreStrike, int[] boundaries, int[] expected)
    {
        EnhanceResultDto result = Result(after > before ? "great_success" : "failure", before, after);
        result.Special = new EnhanceSpecialDto { Boundaries = boundaries, IsPreStrike = isPreStrike };
        EnhancePresentationPlan plan = Plan(result);

        var shown = new List<int>();
        if (plan.HasSpecialBeforeStrike)
        {
            shown.Add(plan.AttemptBoundary);
        }
        if (plan.HasSpecialOnReveal)
        {
            shown.Add(plan.ReachedBoundary);
        }

        Assert.AreEqual(expected, shown);
    }

    [TestCase("success", 4, 4, null, true)]
    [TestCase("great_success", 4, 4, null, true)]
    [TestCase("success", 5, 4, null, false)]
    [TestCase("success", 1, 0, null, false)]
    [TestCase("failure", 4, 4, null, false)]
    [TestCase("destroy", 4, 4, "full", false)]
    public void 구간_진입_강조는_같은_구간의_다음_성공에만_이어진다(
        string type, int tier, int previousTier, string protection, bool expected)
    {
        var diff = new EquipmentEvolutionDiff(EquipmentTestData.CreateResolver(), 10, 11);
        var entry = new EnhancePresentationPlan(Result("great_success", 10, 12), diff, 4, 2);
        EnhanceResultDto result = Result(type, 10, 11);
        result.Protection = protection == null ? null : new EnhanceProtectionDto { Type = protection };

        Assert.AreEqual(4, entry.EntryTier);
        Assert.AreEqual(expected, new EnhancePresentationPlan(result, diff, tier, previousTier).ContinuesEntry(entry));
    }

    [TestCase("failure", 50, 0, 6, 14)]
    [TestCase("failure", 30, 0, 5, 11)]
    [TestCase("destroy", 20, 0, 4, 8)]
    [TestCase("failure", 10, 0, 3, 0)]
    [TestCase("failure", 50, 25, 6, 0)]
    [TestCase("success", 50, 51, 6, 0)]
    public void 높은_콤보가_0이_될_때만_조각을_낸다(string type, int before, int after, int previousTier, int expected)
    {
        EnhanceResultDto result = Result(type, 10, 10);
        result.PreviousCombo = before;
        result.NewCombo = after;
        var diff = new EquipmentEvolutionDiff(EquipmentTestData.CreateResolver(), 10, 10);

        Assert.AreEqual(expected, ComboBreakLayer.GetCount(new EnhancePresentationPlan(result, diff, 0, previousTier)));
    }

    [Test]
    public void 검을_바꾸거나_회차에_돌아오면_이전_연출을_취소한다()
    {
        int cancels = 0;
        CreateEffects().Cancelled += () => cancels++;

        _equipmentManager.ApplyStateChanges(Parse(EquipmentState(9)));
        Assert.AreEqual(0, cancels);
        _equipmentManager.ApplyStateChanges(Parse(EquipmentState(9).Replace(ActiveId.ToString(), Guid.NewGuid().ToString())));
        Assert.AreEqual(1, cancels);
        _runState.Restore(Parse("{}"));
        Assert.AreEqual(2, cancels);
    }

    [Test]
    public void 파괴로_받은_새_검은_결과_연출을_취소하지_않는다()
    {
        int cancels = 0;
        CreateEffects().Cancelled += () => cancels++;
        EnhanceResultDto result = Result("destroy", 10, 10);
        result.IsDestroyed = true;
        _repository.Response = Response(result, 0, 0);
        string changes = _repository.Response.StateChanges.GetRawText().Replace(ActiveId.ToString(), Guid.NewGuid().ToString());
        _repository.Response.StateChanges = Parse(changes);
        int reveals = 0;

        var task = _enhanceManager.EnhanceAsync(null, _ => UniTask.CompletedTask, _ =>
        {
            reveals++;
            return UniTask.CompletedTask;
        });
        _nowMs = 300;
        _repository.Complete();
        task.GetAwaiter().GetResult();

        Assert.AreNotEqual(ActiveId, _equipmentManager.Active.InstanceId);
        Assert.AreEqual(1, reveals);
        Assert.AreEqual(0, cancels);
    }

    [Test]
    public void 특수_연출_중_회차가_바뀌면_이전_망치질과_뒤_연출을_시작하지_않는다()
    {
        PlayEnhanceEffectUseCase effects = CreateEffects();
        var special = new UniTaskCompletionSource();
        int strikes = 0;
        int buffs = 0;
        effects.SpecialRequested += _ => special.Task;
        effects.StrikeRequested += _ => strikes++;
        effects.BuffRequested += _ =>
        {
            buffs++;
            return UniTask.CompletedTask;
        };
        EnhanceResultDto result = Result("failure", 49, 49);
        result.Special = new EnhanceSpecialDto { Boundaries = new[] { 50 }, IsPreStrike = true };
        EnhanceResultDto jumped = Result("failure", 48, 48);
        jumped.Special = new EnhanceSpecialDto { Boundaries = new[] { 50 } };

        UniTask strike = effects.StrikeAsync(Plan(result));
        UniTask reveal = effects.RevealAsync(Plan(jumped));
        _runState.Restore(Parse("{}"));
        special.TrySetResult();
        strike.GetAwaiter().GetResult();
        reveal.GetAwaiter().GetResult();

        Assert.AreEqual(0, strikes);
        Assert.AreEqual(0, buffs);
    }

    private PlayEnhanceEffectUseCase CreateEffects()
    {
        return new PlayEnhanceEffectUseCase(_enhanceManager, null, null, null, null, null);
    }

    [Test]
    public void 회차에_돌아오면_저장된_목표를_반영한_뒤_한번만_알린다()
    {
        var display = new GetEnhanceDisplayUseCase(_enhanceManager);
        var levels = new List<int?>();
        display.Restored += () => levels.Add(_enhanceManager.TargetLevel);
        JsonElement state = Parse(@"{""enhance"":{""combo"":0,""target_level"":40,""target_enabled"":false,
            ""preview"":{""cost"":26,""is_affordable"":true,""probabilities"":{},""steps"":[]}}}");

        _enhanceManager.ApplyStateChanges(state);
        Assert.IsEmpty(levels);
        _runState.Restore(state);

        Assert.AreEqual(new int?[] { 40 }, levels);
        Assert.IsNull(display.Execute().TargetLevel);
    }

    [TestCase(false)]
    [TestCase(true)]
    public void 상태를_다시_받으면_고르던_목표를_저장된_목표로_되돌린다(bool saving)
    {
        var root = new GameObject("Target", typeof(RectTransform));
        try
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var panel = root.AddComponent<TargetLevelPanel>();
            FieldInfo Field(string name) => typeof(TargetLevelPanel).GetField(name, flags);
            GameObject Child(string name)
            {
                var child = new GameObject(name, typeof(RectTransform));
                child.transform.SetParent(root.transform);
                return child;
            }
            // EditMode 어셈블리에는 uGUI 직접 참조가 없다.
            foreach (string name in new[] { "_enableButton", "_disableButton" })
            {
                Field(name).SetValue(panel, Child(name).AddComponent(Field(name).FieldType));
            }
            var text = Child("_levelText").AddComponent<TMPro.TextMeshProUGUI>();
            Field("_levelText").SetValue(panel, text);
            var status = Child("_statusText").AddComponent<TMPro.TextMeshProUGUI>();
            Field("_statusText").SetValue(panel, status);
            Field("_autoSaleNotice").SetValue(panel, Child("_autoSaleNotice"));
            Field("_stepButtons").SetValue(panel, Array.CreateInstance(Field("_stepButtons").FieldType.GetElementType(), 0));
            panel.Initialize(new SetEnhanceTargetUseCase(_enhanceManager), new GetEnhanceDisplayUseCase(_enhanceManager));

            typeof(TargetLevelPanel).GetMethod("OnEnable", flags).Invoke(panel, null);
            Assert.AreEqual("목표 +15", status.text);
            typeof(TargetLevelPanel).GetMethod("Select", flags).Invoke(panel, new object[] { 70 });
            Field("_saving").SetValue(panel, saving);
            Assert.IsTrue(root.activeSelf);
            _runState.Restore(Parse(EquipmentState(10)));

            Assert.IsTrue(root.activeSelf);
            Assert.AreEqual("+15", text.text);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    [Test]
    public void FinalDefenseBlocksEvenWhenEquipmentDoesNotChange()
    {
        var result = Result("destroy", 99, 99);
        result.Protection = new EnhanceProtectionDto { Type = "full" };
        result.IsFinal = true;
        var plan = Plan(result);
        Assert.AreEqual(EquipmentEffect.None, plan.EquipmentEffect);
        Assert.IsTrue(plan.IsBlocking);
    }

    [Test]
    public void 최종_강화는_10단위_연출_대신_최종_진화를_쓴다()
    {
        EnhanceResultDto result = Result("success", 99, 100);
        result.IsFinal = true;
        result.Special.Boundaries = new[] { 100 };
        result.Evolution.FirstReachedIndices = new[] { 20 };

        EnhancePresentationPlan plan = Plan(result);

        Assert.That(plan.HasSpecialOnReveal, Is.False);
        Assert.That(plan.EquipmentEffect, Is.EqualTo(EquipmentEffect.FinalEvolution));
    }

    [Test]
    public void 파괴와_자동_보관은_새_장비_연출을_쓰고_자동_판매는_판매_연출에_맡긴다()
    {
        EnhanceResultDto broken = Result("destroy", 20, 20);
        broken.IsDestroyed = true;
        EnhanceResultDto stored = Result("success", 14, 15);
        stored.Evolution.FirstReachedIndices = new[] { 3 };
        stored.AutoAction = new EnhanceAutoActionDto { Type = "stored" };
        EnhanceResultDto sold = Result("success", 14, 15);
        sold.AutoAction = new EnhanceAutoActionDto { Type = "sold", Sale = new SellResponseDto() };

        Assert.That(Plan(broken).EquipmentEffect, Is.EqualTo(EquipmentEffect.NewEquipment));
        Assert.That(Plan(stored).EquipmentEffect, Is.EqualTo(EquipmentEffect.NewEquipment));
        Assert.That(Plan(sold).EquipmentEffect, Is.EqualTo(EquipmentEffect.None));
        Assert.That(Plan(sold).IsBlocking, Is.True);
    }

    [Test]
    public void 새로_얻은_효과의_시너지만_발동으로_본다()
    {
        EnhanceResultDto result = Result("success", 10, 11);
        result.SynergyChanges = new EnhanceSynergyDto
        {
            Consumed = new[] { "SB02" },
            Granted = new[] { new PendingEffectDto { EffectId = "SB01", SourceSynergyId = "S02" } }
        };

        Assert.That(Plan(result).TriggeredSynergyIds, Is.EqualTo(new[] { "S02" }));
        Assert.That(Plan(Result("success", 10, 11)).TriggeredSynergyIds, Is.Empty);
    }

    [TestCase("failure", 7, 1)]
    [TestCase("failure", 0, 0)]
    [TestCase("success", 7, 0)]
    public void 일반_실패에도_콤보가_남으면_영원의_망치질이_발동했다(string type, int combo, int expected)
    {
        EnhanceResultDto result = Result(type, 10, 10);
        result.NewCombo = combo;

        Assert.That(Plan(result).TriggeredSynergyIds.Count(id => id == "S06"), Is.EqualTo(expected));
    }

    [TestCase("success", null, 4)]
    [TestCase("great_success", null, 4)]
    [TestCase("failure", null, 0)]
    [TestCase("destroy", "full", 0)]
    [TestCase("slip", "drop_nullify", 0)]
    public void 성공한_콤보만_강조한다(string type, string protection, int expected)
    {
        EnhanceResultDto result = Result(type, 10, 10);
        result.NewCombo = 10;
        result.Protection = protection == null ? null : new EnhanceProtectionDto { Type = protection };
        var plan = new EnhancePresentationPlan(result, new EquipmentEvolutionDiff(EquipmentTestData.CreateResolver(), 10, 10), 4);

        Assert.That(plan.ComboEffectTier, Is.EqualTo(expected));
        var catalog = UnityEditor.AssetDatabase.LoadAssetAtPath<EnhanceEffectCatalog>(
            "Assets/07_Data/Enhance/EnhanceEffectCatalog.asset");
        Assert.That(catalog.Get(plan).Sprite != null, Is.True);
        Assert.That(catalog.GetComboSound(0), Is.Null);
    }

    [TestCase("success", "SE02_Success")]
    [TestCase("great_success", "SE04_Great")]
    [TestCase("destroy", "SE07_Break")]
    public void 강화_카탈로그의_타격과_결과가_WAV와_일치한다(string type, string file)
    {
        var result = Result(type, 10, 11);
        result.IsDestroyed = type == "destroy";
        var plan = Plan(result);
        var catalog = CopyCatalog();
        try
        {
            // 기존 참조가 있으면 연결 도구가 잘못된 매핑을 덮어 가리지 않도록 먼저 검사한다.
            if (catalog.StrikeSound != null)
            {
                AssertClip(catalog.StrikeSound, "SE01_Hammer_01");
            }

            if (catalog.Get(plan).Sound != null)
            {
                AssertClip(catalog.Get(plan).Sound, file);
            }

            catalog.LoadEnhancementSounds();
            AssertClip(catalog.StrikeSound, "SE01_Hammer_01");
            AssertClip(catalog.Get(plan).Sound, file);
            var playback = catalog.Resolve(plan);
            Assert.AreSame(playback.Effect, catalog.Resolve(plan).Effect);
            Assert.AreSame(catalog.Get(plan).Sound, playback.Sound);
            Assert.AreEqual(catalog.Get(plan).Seconds, playback.Seconds);
            if (result.IsDestroyed)
            {
                var guarded = Result("destroy", 10, 10);
                guarded.Protection = new EnhanceProtectionDto { Type = "full" };
                Assert.That(catalog.Get(Plan(guarded)).Sound, Is.Not.EqualTo(catalog.Get(plan).Sound));
            }
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(catalog);
        }
    }

    [Test]
    public void 같은_응답을_새_객체로_받아도_결과음은_한번만_재생한다()
    {
        var catalog = CopyCatalog();
        try
        {
            var playback = new EnhanceSoundPlayback();
            var clips = new List<AudioClip>();
            int stops = 0;
            EnhancePresentationPlan Hit(string id) => new(Result("success", 10, 11),
                new EquipmentEvolutionDiff(EquipmentTestData.CreateResolver(), 10, 11), 0, requestId: id);
            bool Swing(EnhancePresentationPlan plan) => playback.BeginSwing(plan, catalog, () => stops++, clips.Add);
            var first = Hit("first");
            var duplicate = Hit("first");
            Assert.IsTrue(Swing(first));
            Assert.IsFalse(Swing(duplicate));
            Assert.IsFalse(playback.Reveal(duplicate, catalog, clips.Add));
            Assert.IsTrue(playback.Reveal(first, catalog, clips.Add));
            Assert.IsFalse(Swing(Hit("first")));
            var next = Hit("second");
            Assert.IsTrue(Swing(next));
            Assert.IsTrue(playback.Reveal(next, catalog, clips.Add));
            Assert.AreEqual(2, stops);
            Assert.AreEqual(2, clips.Count(clip => clip == catalog.Resolve(first).Sound));
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(catalog);
        }
    }

    [Test]
    public void 취소와_다음_타격_뒤에는_이전_결과를_버리고_같은_클립을_한번만_재생한다()
    {
        var catalog = CopyCatalog();
        try
        {
            catalog.LoadEnhancementSounds();
            var playback = new EnhanceSoundPlayback();
            var played = new List<AudioClip>();
            var old = Plan(Result("great_success", 10, 12));
            var next = new EnhancePresentationPlan(Result("success", 10, 11),
                new EquipmentEvolutionDiff(EquipmentTestData.CreateResolver(), 10, 11), 1);
            var serialized = new SerializedObject(catalog);
            var combos = serialized.FindProperty("_comboSounds");
            combos.arraySize = 1;
            combos.GetArrayElementAtIndex(0).objectReferenceValue = catalog.Get(next).Sound;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            int stops = 0;
            bool Swing(EnhancePresentationPlan plan) => playback.BeginSwing(plan, catalog, () => stops++, played.Add);

            Assert.IsTrue(Swing(old));
            Assert.IsFalse(Swing(old));
            Assert.That(played, Is.EqualTo(new[] { catalog.SwingSound }));
            playback.Cancel();
            Assert.IsFalse(playback.Reveal(old, catalog, played.Add));
            Assert.IsTrue(Swing(old));
            Assert.IsTrue(Swing(next));
            Assert.IsFalse(playback.Reveal(old, catalog, played.Add));
            // 소리는 버려도 앞 결과의 화면 표시는 한 번 남긴다.
            Assert.IsTrue(playback.TakeOvertaken(old));
            Assert.IsFalse(playback.TakeOvertaken(old));
            Assert.IsTrue(playback.Reveal(next, catalog, played.Add));
            Assert.IsFalse(playback.TakeOvertaken(next));
            Assert.IsFalse(playback.Reveal(next, catalog, played.Add));
            Assert.IsFalse(Swing(next));
            Assert.That(stops, Is.EqualTo(2));
            Assert.That(played, Is.EqualTo(new[]
            {
                catalog.SwingSound, catalog.SwingSound, catalog.SelectedStrikeSound, catalog.Get(next).Sound
            }));
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(catalog);
        }
    }

    [Test]
    public void 망치_변형을_선택하고_다시_연결해도_선택을_유지한다()
    {
        var catalog = CopyCatalog();
        try
        {
            catalog.LoadEnhancementSounds();
            AssertClip(catalog.SwingSound, "SE32_Swing");
            for (int i = 0; i < 5; i++)
            {
                var serialized = new SerializedObject(catalog);
                serialized.FindProperty("_hammer").enumValueIndex = i;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                catalog.LoadEnhancementSounds();
                AssertClip(catalog.SelectedStrikeSound, $"SE01_Hammer_{i + 1:00}");
            }
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(catalog);
        }
    }

    [Test]
    public void 선택한_변형과_휘두르기_음원이_없으면_결과_공개에_기본음을_쓴다()
    {
        var catalog = CopyCatalog();
        try
        {
            catalog.LoadEnhancementSounds();
            var serialized = new SerializedObject(catalog);
            serialized.FindProperty("_hammer").enumValueIndex = 4;
            serialized.FindProperty("_strikeVariants").GetArrayElementAtIndex(3).objectReferenceValue = null;
            serialized.FindProperty("_swingSound").objectReferenceValue = null;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            var playback = new EnhanceSoundPlayback();
            var played = new List<AudioClip>();
            var plan = Plan(Result("success", 10, 11));
            playback.BeginSwing(plan, catalog, () => { }, played.Add);
            Assert.That(played, Is.Empty);
            playback.Reveal(plan, catalog, played.Add);
            Assert.That(played, Is.EqualTo(new[] { catalog.StrikeSound, catalog.Get(plan).Sound }));
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(catalog);
        }
    }

    [Test]
    public void 휘두르기와_결과에_같은_변형음을_지정하면_타격_때만_재생한다()
    {
        var catalog = CopyCatalog();
        try
        {
            catalog.LoadEnhancementSounds();
            var serialized = new SerializedObject(catalog);
            serialized.FindProperty("_hammer").enumValueIndex = 1;
            serialized.FindProperty("_swingSound").objectReferenceValue =
                serialized.FindProperty("_strikeVariants").GetArrayElementAtIndex(0).objectReferenceValue;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            var plan = Plan(Result("success", 10, 11));
            catalog.Get(plan).Sound = catalog.SelectedStrikeSound;
            var playback = new EnhanceSoundPlayback();
            var played = new List<AudioClip>();
            playback.BeginSwing(plan, catalog, () => { }, played.Add);
            Assert.That(played, Is.Empty);
            playback.Reveal(plan, catalog, played.Add);
            Assert.That(played, Is.EqualTo(new[] { catalog.SelectedStrikeSound }));
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(catalog);
        }
    }

    [Test]
    public void HammerAvoidsLastClipAndFinalStrikeHidesOutcome()
    {
        var catalog = CopyCatalog();
        try
        {
            catalog.LoadEnhancementSounds();
            var playback = new EnhanceSoundPlayback();
            var played = new List<AudioClip>();
            var serialized = new SerializedObject(catalog);
            serialized.FindProperty("_finalStrike").objectReferenceValue = catalog.StrikeSound;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            AudioClip previous = null;
            for (int i = 0; i < 12; i++)
            {
                var plan = Plan(Result("success", 10, 11));
                playback.BeginSwing(plan, catalog, () => { }, played.Add);
                Assert.IsTrue(playback.Reveal(plan, catalog, played.Add));
                Assert.AreNotEqual(previous, playback.Strike);
                previous = playback.Strike;
            }

            played.Clear();
            var final = Result("destroy", 99, 99);
            final.IsFinal = true;
            final.IsDestroyed = true;
            var last = Plan(final);
            playback.BeginSwing(last, catalog, () => { }, played.Add);
            Assert.That(played, Is.Empty);
            Assert.IsTrue(playback.Reveal(last, catalog, played.Add));
            Assert.IsFalse(playback.Reveal(last, catalog, played.Add));
            Assert.That(played, Is.EqualTo(new[] { catalog.StrikeSound }));
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(catalog);
        }
    }

    [Test]
    public void GuaranteedSoundDoesNotChangeSharedSuccessRow()
    {
        var catalog = CopyCatalog();
        try
        {
            catalog.LoadEnhancementSounds();
            var serialized = new SerializedObject(catalog);
            serialized.FindProperty("_guaranteedSound").objectReferenceValue = catalog.StrikeSound;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            var success = Plan(Result("success", 10, 11));
            var original = catalog.Resolve(success);
            var guaranteed = Result("success", 10, 11);
            guaranteed.IsTutorialAdjusted = true;
            var special = catalog.Resolve(Plan(guaranteed));
            Assert.AreSame(original.Effect, special.Effect);
            Assert.AreSame(catalog.StrikeSound, special.Sound);
            Assert.AreSame(original.Sound, catalog.Resolve(success).Sound);
            Assert.AreEqual(original.Seconds, special.Seconds);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(catalog);
        }
    }

    [TestCase(0, 0, false)]
    [TestCase(30, 3, false)]
    [TestCase(50, 0, true)]
    public void ComboEndOnlyPlaysOnceOnBreak(int before, int after, bool ends)
    {
        var catalog = CopyCatalog();
        try
        {
            var serialized = new SerializedObject(catalog);
            var end = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/05_Audio/SFX/Combo/SE11_ComboEnd.wav");
            Assert.NotNull(end);
            serialized.FindProperty("_comboEnd").objectReferenceValue = end;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            var result = Result("failure", 10, 10);
            result.PreviousCombo = before;
            result.NewCombo = after;
            var plan = Plan(result);
            var playback = new EnhanceSoundPlayback();
            var played = new List<AudioClip>();
            playback.BeginSwing(plan, catalog, () => { }, played.Add);
            playback.Cancel();
            Assert.IsFalse(playback.Reveal(plan, catalog, played.Add));
            playback.BeginSwing(plan, catalog, played.Clear, played.Add);
            Assert.IsTrue(playback.Reveal(plan, catalog, played.Add));
            Assert.IsFalse(playback.Reveal(plan, catalog, played.Add));
            Assert.AreEqual(ends ? 1 : 0, played.Count(clip => clip == end));
            Assert.AreEqual(ends ? end : catalog.Resolve(plan).Sound, played.Last());
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(catalog);
        }
    }

    [Test]
    public void AssigningOptionalLayersDoesNotStartExtraSounds()
    {
        var catalog = CopyCatalog();
        try
        {
            var serialized = new SerializedObject(catalog);
            var fields = new[]
            {
                ("_strikeEdge", "Enhancement/SE01_L1_Edge"),
                ("_strikeAnvil", "Enhancement/SE01_L2_Anvil"),
                ("_strikeBody", "Enhancement/SE01_L3_Body"),
                ("_strikeOvertone", "Enhancement/SE01_L4_Overtone"),
                ("_strikeDivine", "Enhancement/SE01_L5_Divine"),
                ("_strikeFate", "Enhancement/SE01_L6_Fate"),
                ("_successBloom", "Enhancement/SE02_L1_Bloom"),
                ("_breakShards", "Enhancement/SE07_L1_Shards"),
                ("_breakRupture", "Enhancement/SE07_L2_Rupture"),
                ("_comboChain", "Combo/SE10_L1_Chain"),
            };
            foreach (var (field, path) in fields)
            {
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>($"Assets/05_Audio/SFX/{path}.wav");
                Assert.NotNull(clip, path);
                serialized.FindProperty(field).objectReferenceValue = clip;
            }
            serialized.FindProperty("_comboEnd").objectReferenceValue = null;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            foreach (bool success in new[] { true, false })
            {
                var result = Result(success ? "success" : "destroy", 10, success ? 11 : 0);
                result.PreviousCombo = 4;
                result.NewCombo = success ? 5 : 0;
                result.IsDestroyed = !success;
                var diff = new EquipmentEvolutionDiff(EquipmentTestData.CreateResolver(), 10, result.LevelAfter);
                var plan = new EnhancePresentationPlan(result, diff, success ? 2 : 0, 1);
                var playback = new EnhanceSoundPlayback();
                var played = new List<AudioClip>();
                playback.BeginSwing(plan, catalog, () => { }, played.Add);
                playback.Reveal(plan, catalog, played.Add);
                var expected = new List<AudioClip> { catalog.SwingSound, playback.Strike, catalog.Resolve(plan).Sound };
                if (success)
                {
                    expected.Add(catalog.GetComboSound(2));
                }
                Assert.That(played, Is.EqualTo(expected));
            }
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(catalog);
        }
    }

    private static EnhanceEffectCatalog CopyCatalog()
    {
        var source = AssetDatabase.LoadAssetAtPath<EnhanceEffectCatalog>(
            "Assets/07_Data/Enhance/EnhanceEffectCatalog.asset");
        return UnityEngine.Object.Instantiate(source);
    }

    private static void AssertClip(AudioClip clip, string name)
    {
        Assert.That(AssetDatabase.GetAssetPath(clip), Is.EqualTo($"Assets/05_Audio/SFX/Enhancement/{name}.wav"));
        Assert.That(clip.samples, Is.GreaterThan(0));
    }

    [TestCase("full", ProtectionKind.FullProtection)]
    [TestCase("replace_drop", ProtectionKind.DropReplacement)]
    [TestCase("drop_nullify", ProtectionKind.DropNullified)]
    public void 방어한_결과를_구분한다(string type, ProtectionKind expected)
    {
        EnhanceResultDto result = Result("destroy", 20, 20);
        result.Protection = new EnhanceProtectionDto { Type = type };

        Assert.That(Plan(result).Protection, Is.EqualTo(expected));
    }

    [TestCase("full", EnhanceImpact.Protection)]
    [TestCase("replace_drop", EnhanceImpact.Protection)]
    [TestCase(null, EnhanceImpact.Destruction)]
    public void 지연된_파괴_판정은_한번만_공개하고_새_검은_버프_연출에_맡긴다(string protection, EnhanceImpact expected)
    {
        bool destroyed = protection == null;
        var result = Result("destroy", 10, destroyed ? 0 : 10);
        result.IsDestroyed = destroyed;
        result.Protection = destroyed ? null : new EnhanceProtectionDto { Type = protection };
        _repository.Response = Response(result, result.LevelAfter, 0);
        var equipment = new PlayEquipmentEffectUseCase(_equipmentManager);
        var effects = new PlayEnhanceEffectUseCase(_enhanceManager, null, _sellManager, null, equipment, null);
        var pending = new UniTaskCompletionSource();
        var impacts = new List<EnhanceImpact>();
        int strikes = 0;
        int replacements = 0;
        int extraPlays = 0;
        effects.ResultRequested += plan => impacts.Add(plan.Impact);
        effects.BuffRequested += plan =>
        {
            if (!plan.Result.IsDestroyed)
            {
                return UniTask.CompletedTask;
            }
            replacements++;
            return pending.Task;
        };
        equipment.Requested += _ =>
        {
            extraPlays++;
            return UniTask.CompletedTask;
        };
        var task = _enhanceManager.EnhanceAsync(null, _ =>
        {
            strikes++;
            return UniTask.CompletedTask;
        }, effects.RevealAsync);
        _nowMs = 300;
        Assert.AreEqual(EnhanceBlock.Unavailable, _enhanceManager.Judge(false));
        Assert.AreEqual(0, strikes);
        Assert.IsEmpty(impacts);
        _repository.Complete();
        Assert.AreEqual(destroyed, _buffManager.IsTimerPaused);
        Assert.AreEqual(!destroyed, _sellManager.CanSell);
        pending.TrySetResult();
        task.GetAwaiter().GetResult();
        Assert.AreEqual(1, strikes);
        CollectionAssert.AreEqual(new[] { expected }, impacts);
        Assert.AreEqual(destroyed ? 1 : 0, replacements);
        Assert.AreEqual(0, extraPlays);
        Assert.IsFalse(_buffManager.IsTimerPaused);
        Assert.IsTrue(_sellManager.CanSell);
        Assert.AreEqual(EnhanceBlock.None, _enhanceManager.Judge(false));
    }

    [Test]
    public void 특수_연출을_다시_연결하면_이전_구독은_남지_않는다()
    {
        var root = new GameObject();
        try
        {
            var view = root.AddComponent<SpecialEnhanceEffectView>();
            var old = new PlayEnhanceEffectUseCase(null, null, null, null, null, null);
            var current = new PlayEnhanceEffectUseCase(null, null, null, null, null, null);
            view.Initialize(old);
            view.Initialize(current);
            view.Initialize(current);
            var field = typeof(PlayEnhanceEffectUseCase).GetField(nameof(current.SpecialRequested),
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNull(field.GetValue(old));
            Assert.AreEqual(1, ((Delegate)field.GetValue(current)).GetInvocationList().Length);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    [Test]
    public void 응답_직전_입력은_같은_프레임에_잠금이_풀려도_남지_않는다()
    {
        var root = new GameObject();
        root.SetActive(false);
        try
        {
            var view = root.AddComponent<EnhanceInputView>();
            view.Initialize(new EnhanceUseCase(_enhanceManager, null, null, null));
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var capture = typeof(EnhanceInputView).GetMethod("CaptureInput", flags);
            var key = typeof(EnhanceInputView).GetField("_isKeyPressed", flags);
            var pointer = typeof(EnhanceInputView).GetField("_isPointerPressed", flags);
            _repository.Response = Response(Result("failure", 10, 10), 10, 0);
            var task = _enhanceManager.EnhanceAsync(null, _ => UniTask.CompletedTask, _ => UniTask.CompletedTask);
            _nowMs = 300;
            capture.Invoke(view, new object[] { false });
            capture.Invoke(view, new object[] { true });
            _repository.Complete();
            task.GetAwaiter().GetResult();
            Assert.AreEqual(false, key.GetValue(view));
            Assert.AreEqual(false, pointer.GetValue(view));

            capture.Invoke(view, new object[] { false });
            Assert.AreEqual(true, key.GetValue(view));
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    [TestCase(true, false)]
    [TestCase(false, false)]
    [TestCase(true, true)]
    [TestCase(false, true)]
    public void 같은_프레임에_계정이나_검이_바뀌면_새_입력만_남긴다(bool pointerFirst, bool swap)
    {
        var root = new GameObject();
        root.SetActive(false);
        try
        {
            var view = root.AddComponent<EnhanceInputView>();
            view.Initialize(new EnhanceUseCase(_enhanceManager, null, null, null));
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var capture = typeof(EnhanceInputView).GetMethod("CaptureInput", flags);
            var key = typeof(EnhanceInputView).GetField("_isKeyPressed", flags);
            var pointer = typeof(EnhanceInputView).GetField("_isPointerPressed", flags);
            _buffManager.Presentation.BeginAccount();
            capture.Invoke(view, new object[] { pointerFirst });
            if (swap)
            {
                _equipmentManager.ApplyStateChanges(Parse(EquipmentState(10).Replace(ActiveId.ToString(), Guid.NewGuid().ToString())));
            }
            else
            {
                _buffManager.Presentation.BeginAccount();
            }
            capture.Invoke(view, new object[] { !pointerFirst });
            Assert.AreEqual(pointerFirst, key.GetValue(view));
            Assert.AreEqual(!pointerFirst, pointer.GetValue(view));

            if (swap)
            {
                _equipmentManager.ApplyStateChanges(Parse(EquipmentState(10)));
            }
            else
            {
                _buffManager.Presentation.EndAccount();
            }
            typeof(EnhanceInputView).GetMethod("Update", flags).Invoke(view, null);
            Assert.AreEqual(false, key.GetValue(view));
            Assert.AreEqual(false, pointer.GetValue(view));
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    [TestCase(1, 1)]
    [TestCase(1, 15)]
    public void 교체_복귀_첫_타격은_표시된_새_검만_강화한다(int oldLevel, int nextLevel)
    {
        Guid next = Guid.NewGuid();
        var display = new GetActiveEquipmentDisplayUseCase(_equipmentManager);
        _equipmentManager.ApplyStateChanges(Parse(EquipmentState(oldLevel)));
        var before = display.Execute();
        JsonElement Snapshot(int level) => JsonSerializer.SerializeToElement(new
        {
            active_equipment = new { instance_id = next, current_level = level },
            storage = new object[]
            {
                new { instance_id = ActiveId, current_level = oldLevel, slot_index = 0 }, null, null, null, null
            },
            enhance = new { combo = 0, preview = new { equipment_id = next, level, cost = 11, is_affordable = true } }
        });

        var swap = Snapshot(nextLevel);
        _enhanceManager.ApplyStateChanges(swap);
        Assert.AreEqual(EnhanceBlock.Unavailable, _enhanceManager.Judge(false));
        _equipmentManager.ApplyStateChanges(swap);
        Assert.AreEqual(EnhanceBlock.None, _enhanceManager.Judge(false));
        Assert.AreEqual(next, display.Execute().InstanceId);
        Assert.AreEqual(oldLevel == nextLevel, before.AssetKey == display.Execute().AssetKey);

        var result = Result("success", nextLevel, nextLevel + 1);
        result.EquipmentId = next;
        _repository.Response = new RpcResponseDto<EnhanceResultDto>
        {
            Success = true,
            Result = result,
            StateChanges = Snapshot(nextLevel + 1)
        };
        var hits = new List<Guid>();
        var pending = _enhanceManager.EnhanceAsync(null, plan =>
        {
            hits.Add(plan.Result.EquipmentId);
            return UniTask.CompletedTask;
        }, _ => UniTask.CompletedTask);
        Assert.AreEqual(next, _repository.RequestedEquipment);
        _nowMs = 300;
        _repository.Complete();
        pending.GetAwaiter().GetResult();
        CollectionAssert.AreEqual(new[] { next }, hits);
        Assert.AreEqual(next, display.Execute().InstanceId);
        Assert.AreEqual(nextLevel + 1, display.Execute().Level);
        Assert.AreEqual(ActiveId, _equipmentManager.Storage[0].InstanceId);
        Assert.AreEqual(oldLevel, _equipmentManager.Storage[0].CurrentLevel);
    }

    [TestCase(false, false)]
    [TestCase(false, true)]
    [TestCase(true, false)]
    [TestCase(true, true)]
    public void 같은_단계의_다른_검에_이전_대기_결과를_적용하지_않는다(bool evolution, bool beforeResponse)
    {
        var strike = new UniTaskCompletionSource();
        var result = Result(evolution ? "great_success" : "failure", 10, evolution ? 15 : 10);
        result.EquipmentId = ActiveId;
        if (evolution)
        {
            result.Evolution.FirstReachedIndices = new[] { 3 };
        }
        _repository.Response = Response(result, result.LevelAfter, 0);
        int strikes = 0;
        int reveals = 0;
        var task = _enhanceManager.EnhanceAsync(null, _ =>
        {
            strikes++;
            return strike.Task;
        }, _ =>
        {
            reveals++;
            return UniTask.CompletedTask;
        });
        _nowMs = 300;
        if (!beforeResponse)
        {
            _repository.Complete();
        }
        Guid next = Guid.NewGuid();
        _equipmentManager.ApplyStateChanges(Parse(EquipmentState(10).Replace(ActiveId.ToString(), next.ToString())));
        if (beforeResponse)
        {
            _repository.Complete();
        }
        strike.TrySetResult();
        task.GetAwaiter().GetResult();
        Assert.AreEqual(next, _equipmentManager.Active.InstanceId);
        Assert.AreEqual(beforeResponse ? 0 : 1, strikes);
        Assert.AreEqual(0, reveals);
        Assert.IsFalse(_status.IsInputLocked);
        Assert.IsFalse(_buffManager.IsTimerPaused);
    }

    [Test]
    public void 일반_강화는_응답_뒤_바로_반영하고_다른_입력을_막지_않는다()
    {
        var strike = new UniTaskCompletionSource();
        var states = new List<EnhanceState>();
        _enhanceManager.Changed += () => states.Add(_enhanceManager.State);
        _repository.Response = Response(Result("success", 10, 11), 11, 4);

        _repository.Response.RequestId = "confirmed-hit";
        EnhancePresentationPlan started = null;
        EnhancePresentationPlan shown = null;
        var task = _enhanceManager.EnhanceAsync(null, plan =>
        {
            started = plan;
            return strike.Task;
        }, plan =>
        {
            shown = plan;
            return UniTask.CompletedTask;
        });
        Assert.That(_enhanceManager.Judge(false), Is.EqualTo(EnhanceBlock.Unavailable));
        // 응답이 300ms 뒤에 왔으므로 더 기다리지 않는다.
        _nowMs = 300;
        _repository.Complete();
        task.GetAwaiter().GetResult();

        Assert.AreEqual("confirmed-hit", started.RequestId);
        Assert.IsNull(shown);
        // 타격 연출이 끝나지 않아도 다음 강화를 할 수 있다.
        Assert.That(_equipmentManager.Active.CurrentLevel, Is.EqualTo(11));
        Assert.That(_enhanceManager.GetDisplay().Combo, Is.EqualTo(4));
        Assert.That(_enhanceManager.Judge(false), Is.EqualTo(EnhanceBlock.None));
        Assert.That(states.Distinct(), Is.EqualTo(new[] { EnhanceState.Requesting, EnhanceState.Cooldown, EnhanceState.Idle }));
        strike.TrySetResult();
        Assert.AreSame(started, shown);
    }

    [TestCase("failure")]
    [TestCase("success")]
    [TestCase("destroy")]
    public void 타격_중_계정이_바뀌면_이전_장비와_축복을_공개하지_않는다(string outcome)
    {
        _buffManager.Presentation.BeginAccount();
        var strike = new UniTaskCompletionSource();
        int after = outcome switch { "success" => 15, "destroy" => 0, _ => 10 };
        var result = Result(outcome, 10, after);
        result.IsDestroyed = outcome == "destroy";
        if (outcome == "success")
        {
            result.Evolution.FirstReachedIndices = new[] { 3 };
        }
        _repository.Response = Response(result, after, 0);
        int reveals = 0;
        var task = _enhanceManager.EnhanceAsync(null, _ => strike.Task, _ =>
        {
            reveals++;
            return UniTask.CompletedTask;
        });
        _nowMs = 300;
        _repository.Complete();
        _buffManager.Presentation.BeginAccount();
        _equipmentManager.ApplyStateChanges(Parse(EquipmentState(49)));
        strike.TrySetResult();
        task.GetAwaiter().GetResult();
        Assert.AreEqual(49, _equipmentManager.Active.CurrentLevel);
        Assert.AreEqual(0, reveals);
        Assert.IsNull(_buffManager.Presentation.Changes());
        Assert.IsFalse(_status.IsInputLocked);
        Assert.IsFalse(_buffManager.IsTimerPaused);
    }

    [Test]
    public void 진화_연출은_타격_뒤에_반영하고_끝날_때까지_입력과_B02를_멈춘다()
    {
        var strike = new UniTaskCompletionSource();
        var reveal = new UniTaskCompletionSource();
        EnhanceResultDto result = Result("success", 14, 15);
        result.Evolution.FirstReachedIndices = new[] { 3 };
        _repository.Response = Response(result, 15, 4);

        var task = _enhanceManager.EnhanceAsync(null, _ => strike.Task, _ => reveal.Task);
        _nowMs = 300;
        _repository.Complete();

        Assert.That(_enhanceManager.State, Is.EqualTo(EnhanceState.SpecialAnimating));
        Assert.That(_equipmentManager.Active.CurrentLevel, Is.EqualTo(10));
        strike.TrySetResult();
        Assert.That(_equipmentManager.Active.CurrentLevel, Is.EqualTo(15));
        Assert.That(_sellManager.CanSell, Is.False);
        Assert.That(_buffManager.IsTimerPaused, Is.True);
        reveal.TrySetResult();
        task.GetAwaiter().GetResult();

        Assert.That(_enhanceManager.State, Is.EqualTo(EnhanceState.Idle));
        Assert.That(_sellManager.CanSell, Is.True);
        Assert.That(_buffManager.IsTimerPaused, Is.False);
    }

    [Test]
    public void 거절되면_연출_없이_다시_강화할_수_있다()
    {
        _repository.Response = new RpcResponseDto<EnhanceResultDto> { ErrorCode = RpcErrorCode.InsufficientGold };
        var task = _enhanceManager.EnhanceAsync(
            null, _ => throw new AssertionException("연출하면 안 된다."), _ => throw new AssertionException("연출하면 안 된다."));
        _nowMs = 300;
        _repository.Complete();

        Assert.That(task.GetAwaiter().GetResult().ErrorCode, Is.EqualTo(RpcErrorCode.InsufficientGold));
        Assert.That(_enhanceManager.State, Is.EqualTo(EnhanceState.Idle));
    }

    [Test]
    public void 미리보기만_온_응답은_콤보와_목표를_지우지_않는다()
    {
        _enhanceManager.ApplyStateChanges(Parse(@"{""enhance"":{""preview"":{""cost"":999,""is_affordable"":false,
            ""probabilities"":{},""steps"":[]}}}"));

        Assert.That(_enhanceManager.GetDisplay().Combo, Is.EqualTo(3));
        Assert.That(_enhanceManager.Cost, Is.EqualTo(999));
        Assert.That(_enhanceManager.Judge(false), Is.EqualTo(EnhanceBlock.InsufficientGold));
    }

    [Test]
    public void 보관함_응답은_콤보와_정지만_바꾸고_목표는_그대로_둔다()
    {
        _enhanceManager.ApplyStateChanges(Parse($@"{{""enhance"":{{""combo"":0,""paused_equipment_id"":""{ActiveId}"",""preview"":null}}}}"));

        Assert.That(_enhanceManager.GetDisplay().Combo, Is.Zero);
        Assert.That(_enhanceManager.State, Is.EqualTo(EnhanceState.TargetReached));
        Assert.That(_enhanceManager.TargetLevel, Is.EqualTo(15));
    }

    [Test]
    public void B02_표본은_접수할_때의_경과_시간이다()
    {
        Assert.That(_buffManager.TimerSample, Is.Null);
        Guid id = Guid.NewGuid();
        _buffManager.ApplyStateChanges(Parse($@"{{""buffs"":[{{""source_id"":""B02"",""instance_id"":""{id}"",
            ""duration_ms"":30000,""remaining_ms"":25000}}]}}"));

        _nowMs = 1000;
        Assert.That(_buffManager.TimerSample.InstanceId, Is.EqualTo(id));
        Assert.That(_buffManager.TimerSample.ElapsedMs, Is.EqualTo(6000));
        _nowMs = 99000;
        Assert.That(_buffManager.TimerSample.ElapsedMs, Is.EqualTo(30000));
    }

    [TestCase(true)]
    [TestCase(false)]
    public void DetailWaitsForMatchingEquipmentAndRefreshesAfterRelicDepletion(bool previewFirst)
    {
        var next = Guid.NewGuid();
        void Preview(Guid id, int level, decimal rate) => _enhanceManager.ApplyStateChanges(
            JsonSerializer.SerializeToElement(new
            {
                enhance = new
                {
                    preview = new
                    {
                        equipment_id = id,
                        level,
                        probabilities = new { success = rate },
                        steps = new[] { new { stage = "relic", success = rate } }
                    }
                }
            }));
        void Equip() => _equipmentManager.ApplyStateChanges(Parse(EquipmentState(10).Replace(ActiveId.ToString(), next.ToString())));

        Preview(ActiveId, 10, 0.7m);
        Assert.AreEqual(70m, _enhanceManager.GetDisplay().Breakdown.Final.Success);
        if (previewFirst)
        {
            Preview(next, 10, 0.6m);
        }
        else
        {
            Equip();
        }
        var pending = _enhanceManager.GetDisplay();
        Assert.IsTrue(pending.PreviewPending);
        Assert.IsNull(pending.Preview);
        Assert.IsNull(pending.Breakdown);
        if (previewFirst)
        {
            Equip();
        }
        else
        {
            Preview(next, 10, 0.6m);
        }
        Assert.AreEqual(60m, _enhanceManager.GetDisplay().Breakdown.Rows[0].Success);
        Preview(next, 10, 0.5m);
        Assert.AreEqual(50m, _enhanceManager.GetDisplay().Breakdown.Final.Success);
        Preview(next, 11, 0.4m);
        Assert.IsNull(_enhanceManager.GetDisplay().Breakdown);
    }

    [Test]
    public void ExpiredPreviewStaysUntimedAfterServerRemovesBuff()
    {
        _buffManager.ApplyStateChanges(Parse($@"{{""buffs"":[{{""source_id"":""B02"",""instance_id"":""{Guid.NewGuid()}"",
            ""duration_ms"":5000,""remaining_ms"":1}}]}}"));
        _enhanceManager.ApplyStateChanges(Parse(@"{""enhance"":{""preview"":{
            ""probabilities"":{""great_success"":0.15},""steps"":[],
            ""without_timed"":{""probabilities"":{""great_success"":0.1},""steps"":[]}}}}"));
        decimal Rate() => _enhanceManager.GetDisplay().Breakdown.Final.GreatSuccess;
        Assert.AreEqual(15m, Rate());
        _nowMs = 1;
        _buffManager.RefreshTimer();
        Assert.AreEqual(10m, Rate());
        _buffManager.ApplyStateChanges(Parse(@"{""buffs"":[]}"));
        Assert.AreEqual(10m, Rate());
    }

    [TestCase(false)]
    [TestCase(true)]
    public void AcceptedSamplePrecedesRequestCallbacksAndFailureReleasesOnlyItsPause(bool final)
    {
        _buffManager.ApplyStateChanges(Parse($@"{{""buffs"":[{{""source_id"":""B02"",""instance_id"":""{Guid.NewGuid()}"",
            ""duration_ms"":5000,""remaining_ms"":2000}}]}}"));
        _enhanceManager.Changed += () =>
        {
            if (_enhanceManager.State == EnhanceState.Requesting)
            {
                _nowMs += 50;
            }
        };
        _repository.Response = new RpcResponseDto<EnhanceResultDto> { ErrorCode = RpcErrorCode.InsufficientGold };
        UniTask Ignore(EnhancePresentationPlan _) => UniTask.CompletedTask;
        var task = final
            ? _enhanceManager.EnhanceFinalAsync(Guid.NewGuid(), null, Ignore, Ignore)
            : _enhanceManager.EnhanceAsync(null, Ignore, Ignore);
        Assert.AreEqual(3000L, _repository.Sample.ElapsedMs);
        _nowMs = 300;
        var menu = _buffManager.PauseTimer();
        _repository.Complete();
        task.GetAwaiter().GetResult();
        _nowMs += 100;
        Assert.AreEqual(2000, _buffManager.RemainingMs);
        menu.Dispose();
        _nowMs += 1;
        Assert.AreEqual(1999, _buffManager.RemainingMs);
    }

    private static EnhancePresentationPlan Plan(EnhanceResultDto result)
    {
        return new EnhancePresentationPlan(
            result, new EquipmentEvolutionDiff(EquipmentTestData.CreateResolver(), result.LevelBefore, result.LevelAfter), 0);
    }

    private static EnhanceResultDto Result(string type, int before, int after)
    {
        return new EnhanceResultDto
        {
            InitialResult = type,
            LevelBefore = before,
            LevelAfter = after,
            Evolution = new EnhanceEvolutionDto { FirstReachedIndices = Array.Empty<int>() },
            Special = new EnhanceSpecialDto { Boundaries = Array.Empty<int>() }
        };
    }

    private static RpcResponseDto<EnhanceResultDto> Response(EnhanceResultDto result, int level, int combo)
    {
        string changes = EquipmentState(level).TrimEnd('}') + "}," + EnhanceChange(combo, true).TrimStart('{');
        return new RpcResponseDto<EnhanceResultDto> { Success = true, Result = result, StateChanges = Parse(changes) };
    }

    private static string EquipmentState(int level)
    {
        return $@"{{""storage"":[null,null,null,null,null],""active_equipment"":{{""instance_id"":""{ActiveId}"",""current_level"":{level}}}}}";
    }

    private static string EnhanceChange(int combo, bool isAffordable)
    {
        return $@"{{""enhance"":{{""combo"":{combo},""target_level"":15,""target_enabled"":true,
            ""preview"":{{""cost"":26,""is_affordable"":{(isAffordable ? "true" : "false")},""probabilities"":{{}},""steps"":[]}}}}}}";
    }

    private static EquipmentInstance Equipment(int level)
    {
        return new EquipmentInstance(new EquipmentInstanceDto { InstanceId = Guid.NewGuid(), CurrentLevel = level });
    }

    private static JsonElement Parse(string json)
    {
        using JsonDocument document = JsonDocument.Parse(json);
        return document.RootElement.Clone();
    }

    private static IEnumerable<EnhanceComboTierDto> CreateTiers()
    {
        return new[] { 0, 3, 5, 7, 10 }.Select((combo, tier) => new EnhanceComboTierDto { MinCombo = combo, Tier = tier });
    }

    // 장비 규칙에 강화 규칙을 더한 기획 데이터
    private static MasterDataManager CreateMasterData()
    {
        MasterDataManager masterData = EquipmentTestData.CreateMasterData();
        string[] equipmentIds = { EquipmentConfigDto.ContentId, EquipmentDefinitionDto.ContentId, EquipmentGradeDto.ContentId };
        IEnumerable<BalanceRuleDto> rules = equipmentIds
            .SelectMany(id => masterData.Rules.GetAll(EquipmentConfigDto.SystemType, id))
            .Concat(CreateTiers().Select(tier => Rule(EnhanceComboTierDto.ContentId, tier.Tier, tier)))
            .Append(Rule(EnhanceConfigDto.ContentId, 0, Config));
        typeof(MasterDataManager).GetProperty(nameof(MasterDataManager.Rules))
            .GetSetMethod(true).Invoke(masterData, new object[] { new BalanceRuleSet("test", rules.ToList()) });
        return masterData;
    }

    private static BalanceRuleDto Rule<T>(string contentId, int level, T data)
    {
        return new BalanceRuleDto
        {
            SystemType = EnhanceConfigDto.SystemType,
            ContentId = contentId,
            RuleLevel = level,
            RuleData = JsonSerializer.SerializeToElement(data)
        };
    }

    // 시험이 정한 때에 정한 응답을 돌려준다.
    private class FakeRepository : EnhanceRepository
    {
        private readonly UniTaskCompletionSource<RpcResponseDto<EnhanceResultDto>> _completion = new();

        public FakeRepository() : base(null)
        {
        }

        public RpcResponseDto<EnhanceResultDto> Response { get; set; }

        public BuffTimerSampleDto Sample { get; private set; }
        public Guid RequestedEquipment { get; private set; }

        public override UniTask<RpcResponseDto<EnhanceResultDto>> EnhanceFinalAsync(
            Guid equipmentId, Guid attemptId, BuffTimerSampleDto buffTimer, PlayTimeDto playTime)
        {
            return EnhanceAsync(equipmentId, buffTimer, playTime);
        }

        public void Complete()
        {
            _completion.TrySetResult(Response);
        }

        public override UniTask<RpcResponseDto<EnhanceResultDto>> EnhanceAsync(
            Guid equipmentId, BuffTimerSampleDto buffTimer, PlayTimeDto playTime)
        {
            RequestedEquipment = equipmentId;
            Sample = buffTimer;
            return _completion.Task;
        }
    }
}
