using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using System.Text.Json;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEngine.TestTools;

// CDX-29: 강화 결과의 도감 연출이 정해진 시점에 한 번만 나오는지 확인한다.
public class WatchCodexTests
{
    private RequestStatusManager _status;
    private PlayCodexEventsUseCase _codex;
    private PlayEnhanceEffectUseCase _effects;
    private string _currentRun;
    private int _shows;

    [SetUp]
    public void SetUp()
    {
        _shows = 0;
        _currentRun = "run";
        MasterDataManager master = EquipmentTestData.CreateMasterData();
        var config = new BalanceRuleDto
        {
            SystemType = "codex",
            ContentId = "codex_config",
            RuleData = JsonSerializer.SerializeToElement(new { category_seconds = 3, complete_seconds = 5 })
        };
        SetProperty(master, nameof(MasterDataManager.Rules), new BalanceRuleSet("test", new[] { config }));
        _status = new RequestStatusManager();
        var manager = new CodexManager(master, null, new BuffManager(_status, new BuffTimer(() => 0)), _status, null)
        {
            RequestContext = () => ("session", _currentRun)
        };
        manager.Resume(new CodexStateDto { Entries = new CodexEntryDto[0], Growth = new CodexGrowthDto { Target = 55 } });
        _codex = new PlayCodexEventsUseCase(manager, _ =>
        {
            _shows++;
            return UniTask.CompletedTask;
        });
        _effects = new PlayEnhanceEffectUseCase(null, null, null, null, null, null);
        var run = Create<RunManager>();
        SetProperty(run, nameof(RunManager.Run), new RunSummaryDto { RunId = "run" });
        new WatchCodexUseCase(_codex, _status, _effects, run);
    }

    [UnityTest]
    public IEnumerator 일반_강화는_연출이_끝난_뒤_한_번_보여_준다()
    {
        IDisposable inputLock = _status.LockInput();
        Reveal(false);
        yield return WaitFrames();
        Assert.That(_shows, Is.Zero);

        inputLock.Dispose();
        yield return WaitFrames();
        Assert.That(_shows, Is.EqualTo(1));
    }

    [UnityTest]
    public IEnumerator 최종_성공은_회차를_떠난_뒤_상세_확인에서_한_번_보여_준다()
    {
        IDisposable inputLock = _status.LockInput();
        Reveal(true);
        _currentRun = null;
        inputLock.Dispose();
        yield return WaitFrames();
        Assert.That(_shows, Is.Zero);

        _codex.AfterDetailAsync("run").Forget();
        _codex.AfterDetailAsync("run").Forget();
        yield return WaitFrames();
        Assert.That(_shows, Is.EqualTo(1));
    }

    private void Reveal(bool isCleared)
    {
        var plan = Create<EnhancePresentationPlan>();
        SetProperty(plan, nameof(EnhancePresentationPlan.Result), new EnhanceResultDto
        {
            IsCleared = isCleared,
            CodexEvents = new[] { new CodexEventDto { CompletedCategories = new[] { "equipment" } } }
        });
        var requested = (Action<EnhancePresentationPlan>)typeof(PlayEnhanceEffectUseCase)
            .GetField("ResultRequested", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(_effects);
        requested(plan);
    }

    private static IEnumerator WaitFrames()
    {
        return Enumerable.Repeat<object>(null, 5).GetEnumerator();
    }

    private static T Create<T>()
    {
        return (T)FormatterServices.GetUninitializedObject(typeof(T));
    }

    private static void SetProperty(object target, string name, object value)
    {
        target.GetType().GetField($"<{name}>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
    }
}
