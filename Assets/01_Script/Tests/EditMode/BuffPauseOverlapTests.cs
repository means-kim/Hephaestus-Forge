using System;
using System.Text.Json;
using NUnit.Framework;

// 유물 관리창, 회생 안내, 일시정지가 겹칠 때 B02와 실제 플레이 시간이 한 번만 흐르는지 확인한다.
public class BuffPauseOverlapTests
{
    private double _nowMs;
    private BuffManager _manager;
    private HoldBuffTimerUseCase _relics;

    [SetUp]
    public void SetUp()
    {
        _nowMs = 1000;
        _manager = new BuffManager(new RequestStatusManager(), new BuffTimer(() => _nowMs));
        _relics = new HoldBuffTimerUseCase(_manager);
    }

    // 0은 유물 관리창, 1은 회생 안내, 2는 일시정지다.
    [TestCase(0, 1, 2)]
    [TestCase(0, 2, 1)]
    [TestCase(1, 0, 2)]
    [TestCase(1, 2, 0)]
    [TestCase(2, 0, 1)]
    [TestCase(2, 1, 0)]
    public void 어떤_순서로_풀어도_마지막에만_시간이_흐른다(int first, int second, int third)
    {
        Apply(Guid.NewGuid(), 10000);
        double activeMs = _manager.ActiveMs;
        _relics.Set(true);
        IDisposable recovery = _manager.PauseTimer();
        IDisposable pause = _manager.PauseTimer();
        Action[] release = { () => _relics.Set(false), recovery.Dispose, pause.Dispose };

        foreach (int index in new[] { first, second, third })
        {
            _nowMs += 1000;
            Assert.That(_manager.IsTimerPaused, Is.True);
            Assert.That(_manager.RemainingMs, Is.EqualTo(10000));
            Assert.That(_manager.ActiveMs, Is.EqualTo(activeMs));
            // 닫힘을 두 번 알려도 다른 사유의 정지는 남는다.
            release[index]();
            release[index]();
        }

        _nowMs += 500;
        Assert.That(_manager.IsTimerPaused, Is.False);
        Assert.That(_manager.RemainingMs, Is.EqualTo(9500));
        Assert.That(_manager.ActiveMs, Is.EqualTo(activeMs + 500));
    }

    // 회차 밖의 정지는 RunManager처럼 떠날 때 잡고 새 상태를 반영한 뒤 푼다.
    [TestCase(false, false)]
    [TestCase(false, true)]
    [TestCase(true, false)]
    [TestCase(true, true)]
    public void 회차를_바꿔도_정지나_이전_차감이_남지_않는다(bool closeBeforeEntry, bool sameRun)
    {
        Guid id = Guid.NewGuid();
        Apply(id, 10000);
        _nowMs += 1000;
        _relics.Set(true);
        IDisposable pause = _manager.PauseTimer();
        _nowMs += 1000;
        IDisposable outside = _manager.PauseTimer();
        pause.Dispose();
        if (closeBeforeEntry)
        {
            _relics.Set(false);
        }

        _nowMs += 5000;
        Apply(sameRun ? id : Guid.NewGuid(), sameRun ? 9000 : 10000);
        double remainingMs = _manager.RemainingMs;
        Assert.That(remainingMs, Is.EqualTo(sameRun ? 9000 : 10000));
        outside.Dispose();
        // 창이 아직 열려 있으면 새 회차에서도 멈추고, 닫으면 풀린다.
        Assert.That(_manager.IsTimerPaused, Is.EqualTo(!closeBeforeEntry));
        _relics.Set(false);
        Assert.That(_manager.IsTimerPaused, Is.False);
        _nowMs += 300;
        Assert.That(_manager.RemainingMs, Is.EqualTo(remainingMs - 300));
        _relics.Set(true);
        _nowMs += 300;
        Assert.That(_manager.RemainingMs, Is.EqualTo(remainingMs - 300));
    }

    private void Apply(Guid id, int remainingMs)
    {
        _manager.ApplyStateChanges(JsonSerializer.SerializeToElement(new
        {
            buffs = new[]
            {
                new { source_id = "B02", instance_id = id, duration_ms = 10000, remaining_ms = remainingMs }
            }
        }));
    }
}
