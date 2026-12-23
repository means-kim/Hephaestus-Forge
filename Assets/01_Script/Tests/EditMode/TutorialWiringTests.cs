using System;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;

public class TutorialWiringTests
{
    private GameObject _object;
    private RequestStatusManager _status;
    private TutorialManager _tutorial;
    private TutorialUseCase _actions;

    [SetUp]
    public void SetUp()
    {
        _object = new GameObject("test");
        _status = new RequestStatusManager();
        _tutorial = new TutorialManager(new BuffManager(_status, new BuffTimer(() => 0)));
        _actions = new TutorialUseCase(_tutorial, _status);
    }

    [TearDown]
    public void TearDown()
    {
        UnityEngine.Object.DestroyImmediate(_object);
    }

    [Test]
    public void 강화_결과가_첫_강화와_성장과_파괴_버프_안내로_이어진다()
    {
        var watch = new WatchTutorialUseCase(
            _actions, new PlayEnhanceEffectUseCase(null, null, null, null, null, null),
            new PlaySaleEffectUseCase(null, null, null));
        _tutorial.Load(new TutorialHistoryDto());

        watch.Enhance(new EnhanceResultDto
        {
            LevelAfter = 1,
            IsTutorialAdjusted = true,
            CodexEvents = new[] { new CodexEventDto { RegisteredIds = new[] { "equipment_01" } } }
        });
        Assert.That(_actions.AllowsOtherInput, Is.True);
        Assert.That(_tutorial.Changes(out _).Pending, Is.EqualTo(new[] { "T03" }));

        watch.Enhance(new EnhanceResultDto
        {
            IsDestroyed = true,
            BuffEvents = new[] { new BuffEventDto { Type = "acquire", Reason = "destroyed" } }
        });
        Assert.That(_tutorial.Changes(out _).Pending, Is.EqualTo(new[] { "T03", "T11", "T12" }));
    }

    [Test]
    public void 첫_강화_전에는_다른_입력을_끄고_요청_중에는_그대로_둔다()
    {
        var other = _object.AddComponent<BoxCollider2D>();
        var gate = new InputGate();
        var binder = _object.AddComponent<TutorialInputBinder>();
        binder.Initialize(_actions, null, gate, other);

        _tutorial.Load(new TutorialHistoryDto());
        Update(binder);
        Assert.That(other.enabled, Is.False);

        // 유물 창이 먼저 막은 입력은 안내가 끝나도 그 창을 닫을 때까지 켜지 않는다.
        gate.Set("relic", true, other);
        _tutorial.FirstConfirmed();
        Update(binder);
        Assert.That(other.enabled, Is.False);
        gate.Set("relic", false, other);
        Assert.That(other.enabled, Is.True);

        using (_status.LockInput())
        {
            Update(binder);
            Assert.That(other.enabled, Is.True);
        }
    }

    [Test]
    public void 누르고_있는_홀드만_한_번_취소한다()
    {
        int canceled = 0;
        var binder = _object.AddComponent<HoldCancelBinder>();
        var button = _object.AddComponent<HoldButtonView>();
        binder.Initialize(button, () => canceled++);
        Assert.That(binder.Cancel(), Is.False);

        button.OnPointerDown(new PointerEventData(null) { button = PointerEventData.InputButton.Left });
        Assert.That(binder.Cancel(), Is.True);
        Assert.That(binder.Cancel(), Is.False);
        Assert.That(canceled, Is.EqualTo(1));

        button.OnPointerDown(new PointerEventData(null) { button = PointerEventData.InputButton.Left });
        button.OnPointerUp(new PointerEventData(null));
        Assert.That(binder.Cancel(), Is.False);
    }

    // 편집 모드에서는 Update가 불리지 않는다.
    private static void Update(TutorialInputBinder binder)
    {
        typeof(TutorialInputBinder).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(binder, Array.Empty<object>());
    }
}
