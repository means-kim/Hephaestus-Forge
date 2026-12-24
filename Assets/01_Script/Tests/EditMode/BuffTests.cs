using System;
using System.Linq;
using System.Text.Json;
using NUnit.Framework;

// B02의 시간 계산과 서버 응답이 버프 목록에 반영되는 과정을 확인한다.
public class BuffTests
{
    private const string First = "0b8f5ad2-3c1f-4a55-9a5e-1f0d4f3a6c11";
    private const string Second = "1b8f5ad2-3c1f-4a55-9a5e-1f0d4f3a6c11";

    private double _nowMs;
    private RequestStatusManager _requestStatusManager;
    private BuffManager _manager;

    [SetUp]
    public void SetUp()
    {
        _nowMs = 1000;
        _requestStatusManager = new RequestStatusManager();
        _manager = new BuffManager(_requestStatusManager, new BuffTimer(() => _nowMs));
    }

    [Test]
    public void 정지_사유가_겹치면_마지막_토큰이_풀린_뒤에_시간이_흐른다()
    {
        Apply(Timed(First, 5000));
        _nowMs += 1000;
        IDisposable shop = _manager.PauseTimer();
        IDisposable tab = _manager.PauseTimer();
        _nowMs += 9000;
        shop.Dispose();
        shop.Dispose();
        _nowMs += 9000;
        Assert.That(_manager.RemainingMs, Is.EqualTo(4000));
        Assert.That(_manager.IsTimerPaused, Is.True);

        tab.Dispose();
        _nowMs += 500;
        Assert.That(_manager.RemainingMs, Is.EqualTo(3500));
    }

    [Test]
    public void 유물_관리창은_자기_정지만_풀고_다시_열면_또_멈춘다()
    {
        Apply(Timed(First, 5000));
        var relics = new HoldBuffTimerUseCase(_manager);
        double activeMs = _manager.ActiveMs;
        relics.Set(false);
        relics.Set(true);
        relics.Set(true);
        IDisposable tab = _manager.PauseTimer();
        _nowMs += 3000;
        relics.Set(false);
        _nowMs += 3000;
        Assert.That(_manager.RemainingMs, Is.EqualTo(5000));
        Assert.That(_manager.ActiveMs, Is.EqualTo(activeMs));

        tab.Dispose();
        _nowMs += 500;
        Assert.That(_manager.RemainingMs, Is.EqualTo(4500));
        relics.Set(true);
        _nowMs += 500;
        Assert.That(_manager.RemainingMs, Is.EqualTo(4500));
    }

    [Test]
    public void 서버_응답을_기다리는_동안_시간이_멈춘다()
    {
        Apply(Timed(First, 5000));
        _requestStatusManager.Begin();
        _nowMs += 2000;
        _requestStatusManager.End();
        _nowMs += 100;

        Assert.That(_manager.RemainingMs, Is.EqualTo(4900));
        Assert.That(_manager.IsTimerPaused, Is.False);
    }

    [Test]
    public void 만료는_한_번만_알리고_늦은_응답으로_되살아나지_않는다()
    {
        Apply(Timed(First, 5000), Counted("B01", 2));
        int changes = 0;
        _manager.Changed += () => changes++;
        _nowMs += 5000;
        _manager.RefreshTimer();
        _manager.RefreshTimer();
        Assert.That(changes, Is.EqualTo(1));
        Assert.That(Ids(), Is.EqualTo(new[] { "B01" }));

        Apply(Timed(First, 3000), Counted("B01", 2));
        Assert.That(Ids(), Is.EqualTo(new[] { "B01" }));

        // 새로 얻은 B02는 이전 기록과 관계없이 처음부터 시작한다.
        Apply(Timed(Second, 5000));
        Assert.That(_manager.RemainingMs, Is.EqualTo(5000));
        Assert.That(Ids(), Is.EqualTo(new[] { "B02" }));
    }

    [Test]
    public void 같은_버프는_서버와_로컬_중_더_많이_흐른_값을_쓴다()
    {
        Apply(Timed(First, 5000));
        _nowMs += 1000;
        Apply(Timed(First, 4500));
        Assert.That(_manager.RemainingMs, Is.EqualTo(4000));

        Apply(Timed(First, 2000));
        Assert.That(_manager.RemainingMs, Is.EqualTo(2000));
    }

    // 판매와 교체 응답의 B02 잔여 시간은 마지막 저장 시점 값이라 화면보다 클 수 있다.
    [Test]
    public void 회생_판매_응답은_B02를_이어_가고_귀속_버프만_끝낸다()
    {
        Apply(Timed(First, 5000), Counted("B04", 2), Counted("B07", 3));
        _nowMs += 1500;
        IDisposable recovery = _manager.PauseTimer();
        _nowMs += 3000;
        using (_manager.PauseTimer())
        {
            Apply(Timed(First, 5000));
            recovery.Dispose();
            _nowMs += 1000;
            Assert.That(Ids(), Is.EqualTo(new[] { "B02" }));
            Assert.That(_manager.RemainingMs, Is.EqualTo(3500));
            Assert.That(_manager.TimerSample.InstanceId, Is.EqualTo(Guid.Parse(First)));
        }

        _nowMs += 500;
        Assert.That(_manager.RemainingMs, Is.EqualTo(3000));
        // 다른 인스턴스로 바뀌면 이전 경과를 버린다.
        Apply(Timed(Second, 5000));
        Assert.That(_manager.RemainingMs, Is.EqualTo(5000));
        Assert.That(_manager.TimerSample.ElapsedMs, Is.Zero);
    }

    [Test]
    public void 정해진_우선순위와_획득_순서로_정렬한다()
    {
        Apply(Counted("B08", 1), Counted("B04", 2), Counted("B03", 4), Counted("B01", 3), Timed(First, 5000),
            Counted("R12", 6), Counted("SB02", 5), Counted("B05", 7), Counted("SB04", 8));

        Assert.That(Ids(), Is.EqualTo(new[] { "SB04", "B05", "SB02", "R12", "B02", "B01", "B03", "B04", "B08" }));
    }

    [Test]
    public void 버프가_없는_응답은_무시하고_빈_목록은_모두_지운다()
    {
        Apply(Timed(First, 5000));
        _manager.ApplyStateChanges(Parse("{}"));
        Assert.That(Ids(), Is.EqualTo(new[] { "B02" }));

        Apply();
        Assert.That(_manager.Buffs, Is.Empty);
        Assert.That(_manager.RemainingMs, Is.Zero);
    }

    [Test]
    public void SyncDoesNotLoseTimeBetweenClockReads()
    {
        double clock = 0;
        var timer = new BuffTimer(() => clock++);
        Guid id = Guid.Parse(First);
        timer.Sync(id, 5000, 0);
        double start = clock - 1;
        for (int i = 0; i < 100; i++)
        {
            timer.Sync(id, 5000, 0);
        }
        long elapsed = timer.GetSample().ElapsedMs;
        Assert.AreEqual((long)(clock - 1 - start), elapsed);
    }

    private static string Timed(string instanceId, int remainingMs)
    {
        return $@"{{""source_type"":""destruction"",""source_id"":""B02"",""instance_id"":""{instanceId}"",""level"":1,
            ""remaining_uses"":null,""duration_ms"":5000,""remaining_ms"":{remainingMs},""target_level"":null,
            ""equipment_instance_id"":null,""acquired_order"":1,""applicable"":true,""reason"":null}}";
    }

    private static string Counted(string sourceId, int order)
    {
        return $@"{{""source_id"":""{sourceId}"",""remaining_uses"":1,""acquired_order"":{order},""applicable"":true}}";
    }

    private static JsonElement Parse(string json)
    {
        using JsonDocument document = JsonDocument.Parse(json);
        return document.RootElement.Clone();
    }

    private string[] Ids()
    {
        return _manager.Buffs.Select(buff => buff.SourceId).ToArray();
    }

    private void Apply(params string[] buffs)
    {
        _manager.ApplyStateChanges(Parse($@"{{""buffs"":[{string.Join(",", buffs)}]}}"));
    }
}
