using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

// 한도와 재전송이 겹칠 때, 재전송을 기다리는 동안의 철회, 탭 이탈과 종료의 잔여 전송을 확인한다.
public class AnalyticsQueueTests
{
    private PlayerStateDto _player;
    private FakeRepository _repository;
    private AnalyticsConsentManager _consent;
    private AnalyticsEventManager _events;
    private UniTaskCompletionSource _delay;

    [SetUp]
    public void SetUp()
    {
        _delay = null;
        _repository = new FakeRepository();
        var requests = new AnalyticsRequestManager(_ => _delay?.Task ?? UniTask.CompletedTask);
        _consent = new AnalyticsConsentManager(_repository, requests, () => _player);
        _events = new AnalyticsEventManager(_repository, requests, _consent, () => null, () => DateTime.UtcNow);
        _player = new PlayerStateDto
        {
            SessionId = "session",
            Profile = new ProfileDto { LoginId = "tester" },
            Analytics = new AnalyticsPreferenceDto { ParticipationStatus = "accepted", NoticeVersion = AnalyticsPreference.NoticeVersion }
        };
        _consent.SignIn();
    }

    [TestCase(true)]
    [TestCase(false)]
    public void 탭을_떠난_채_계정이나_동의가_바뀌면_겹친_이탈_신호는_새_방문이_아니다(bool switchAccount)
    {
        var flush = new FlushAnalyticsUseCase(_events);
        flush.SetAway(true, 1000);
        Assert.That(_repository.Sent.Count, Is.EqualTo(1));
        if (switchAccount)
        {
            _player.SessionId = "next";
            _player.Profile.LoginId = "other";
            _consent.SignIn();
        }
        else
        {
            Choose(false);
            Choose(true);
        }

        flush.SetAway(true, 1100);
        flush.SetAway(false, 2000);
        flush.SetAway(true, 3000);
        flush.SetAway(false, 3500);
        Flush();

        JsonElement[] events = _repository.Sent.Skip(1).SelectMany(Events).ToArray();
        Assert.That(events.Select(item => item.GetProperty("event_type").GetString()),
            Is.EqualTo(new[] { "browser_inactive", "browser_active" }));
        Assert.That(events.Last().GetProperty("data").GetProperty("duration_ms").GetInt64(), Is.EqualTo(500));
    }

    [Test]
    public void 동의_전과_로그아웃_중에는_창과_탭을_닫아도_제출을_호출하지_않는다()
    {
        var flush = new FlushAnalyticsUseCase(_events);
        var screen = new RecordScreenUseCase(_events, _consent, () => 0);
        _player.Analytics.ParticipationStatus = "pending";
        _consent.SignIn();
        screen.Open("target_level");
        flush.SetAway(true, 0);
        flush.SetAway(false, 100);
        screen.Close("target_level");
        flush.ReturnToTitle();
        Assert.That(_repository.Sent, Is.Empty);

        Choose(true);
        screen.Open("target_level");
        Assert.That(_events.WaitingCount, Is.EqualTo(1));
        // AuthManager가 먼저 플레이어를 비우고 로그아웃 응답 뒤에 화면이 SignedOut을 알린다.
        _player = null;
        flush.SetAway(true, 200);
        flush.ReturnToTitle();
        _consent.SignOut();
        screen.Close("target_level");
        flush.SetAway(false, 400);
        flush.Execute();
        Assert.That(_repository.Sent, Is.Empty);
        Assert.That(_events.WaitingCount, Is.Zero);
    }

    [Test]
    public void 로그아웃한_계정의_응답이_늦어도_새_계정의_화면_체류는_복귀할_때_한_번_보낸다()
    {
        var flush = new FlushAnalyticsUseCase(_events);
        double now = 0;
        var screen = new RecordScreenUseCase(_events, _consent, () => now);
        var old = new UniTaskCompletionSource();
        _repository.Gate = old;
        screen.Open("target_level");
        flush.Execute();
        _consent.SignOut();
        _player.SessionId = "next";
        _player.Profile.LoginId = "other";
        _consent.SignIn();
        _repository.Gate = null;
        now = 100;
        screen.Open("target_level");
        now = 600;
        flush.ReturnToTitle();
        screen.Close("target_level");
        _consent.SignOut();
        old.TrySetResult();

        Assert.That(Sizes(), Is.EqualTo(new[] { 1, 3 }));
        RpcRequestDto current = _repository.Sent.Last();
        Assert.That(current.SessionId, Is.EqualTo("next"));
        JsonElement[] events = Events(current).ToArray();
        Assert.That(events.Select(item => item.GetProperty("event_type").GetString()),
            Is.EqualTo(new[] { "screen_open", "screen_close", "return_title" }));
        Assert.That(events[1].GetProperty("data").GetProperty("duration_ms").GetInt64(), Is.EqualTo(500));
    }

    [Test]
    public void 로그아웃_전_응답이_새_전송_도중에_와도_탭_이탈을_중복_전송하지_않는다()
    {
        var flush = new FlushAnalyticsUseCase(_events);
        var old = new UniTaskCompletionSource();
        _repository.Gate = old;
        Record(30);
        _consent.SignOut();
        _player.SessionId = "next";
        _consent.SignIn();
        var current = new UniTaskCompletionSource();
        _repository.Gate = current;
        flush.SetAway(true, 100);
        Assert.That(Sizes(), Is.EqualTo(new[] { 30, 1 }));
        old.TrySetResult();
        flush.SetAway(false, 300);
        flush.Execute();
        Assert.That(Sizes(), Is.EqualTo(new[] { 30, 1 }));
        _repository.Gate = null;
        current.TrySetResult();
        Assert.That(Sizes(), Is.EqualTo(new[] { 30, 1, 1 }));
        Assert.That(_repository.Sent.Skip(1).SelectMany(Events).Select(item => item.GetProperty("event_type").GetString()),
            Is.EqualTo(new[] { "browser_inactive", "browser_active" }));
        Assert.That(_events.WaitingCount, Is.Zero);
    }

    [Test]
    public void 보내는_동안_한도를_넘으면_기다리던_것만_버리고_일시_실패는_맨_앞으로_돌아온다()
    {
        var queue = new AnalyticsQueue();
        Fill(queue, 1, 1000);
        queue.TakeBatch();
        Fill(queue, 1001, 5);
        Assert.That(queue.Count, Is.EqualTo(1000));

        queue.Complete(new[] { "3" });
        Assert.That(queue.Count, Is.EqualTo(971));
        Assert.That(TakeIds(queue), Is.EqualTo(new[] { "3" }));
        queue.Complete(Array.Empty<string>());
        Assert.That(TakeIds(queue).First(), Is.EqualTo("36"));
    }

    [Test]
    public void 한도를_넘으면_다시_보내려던_것도_오래된_순서로_버린다()
    {
        var queue = new AnalyticsQueue();
        Fill(queue, 1, 1000);
        queue.TakeBatch();
        queue.Complete(new[] { "3", "4" });
        Fill(queue, 1001, 29);
        Assert.That(queue.Count, Is.EqualTo(1000));
        Assert.That(TakeIds(queue), Is.EqualTo(new[] { "4" }));
    }

    [Test]
    public void 응답을_끝내_못_받으면_서른_건이_더_쌓였을_때_같은_요청부터_보낸다()
    {
        _repository.Respond = _ => throw new RequestFailedException(RequestFailure.Transient, null);
        Record(30);
        _repository.Respond = Save;
        Record(29);
        Assert.That(Sizes(), Is.EqualTo(new[] { 30, 30, 30, 30 }));

        Record(1);
        Assert.That(Sizes().Skip(4), Is.EqualTo(new[] { 30, 30 }));
        Assert.That(_repository.Sent.Take(5).Distinct().Count(), Is.EqualTo(1));
        Assert.That(_events.WaitingCount, Is.EqualTo(0));
    }

    [Test]
    public void 다시_보낸_묶음에서_한_건만_일시_실패하면_그_한_건만_새_요청으로_보낸다()
    {
        int count = 0;
        _repository.Respond = request => ++count switch
        {
            1 => throw new RequestFailedException(RequestFailure.Transient, null),
            2 => Reply(request, index => index == 4 ? "retry" : "saved"),
            _ => Save(request)
        };
        Record(30);
        Assert.That(Sizes(), Is.EqualTo(new[] { 30, 30, 1 }));
        Assert.That(_repository.Sent[1], Is.SameAs(_repository.Sent[0]));
        Assert.That(_repository.Sent[2].RequestId, Is.Not.EqualTo(_repository.Sent[0].RequestId));
        Assert.That(Ids(_repository.Sent[2]), Is.EqualTo(new[] { Ids(_repository.Sent[0])[4] }));
    }

    [Test]
    public void 일시_실패가_계속된_이벤트는_서른_건이_더_쌓이면_먼저_따로_보낸다()
    {
        _repository.Respond = request => Reply(request, index => index == 0 ? "retry" : "saved");
        Record(30);
        _repository.Respond = Save;
        _repository.Sent.Clear();
        Record(30);
        Assert.That(Sizes(), Is.EqualTo(new[] { 1, 30 }));
        Assert.That(_events.WaitingCount, Is.EqualTo(0));
    }

    [TestCase(true)]
    [TestCase(false)]
    public void 처리_결과가_빈_응답이면_그_묶음만_끝내고_다음_묶음을_보낸다(bool hasResult)
    {
        _repository.Respond = _ => new RpcResponseDto<AnalyticsReceiptDto>
        {
            Success = true,
            Result = hasResult ? new AnalyticsReceiptDto() : null
        };
        Record(30);
        Assert.That(_events.WaitingCount, Is.EqualTo(0));

        _repository.Respond = Save;
        Record(30);
        Assert.That(Sizes(), Is.EqualTo(new[] { 30, 30 }));
        Assert.That(Ids(_repository.Sent[1]).Intersect(Ids(_repository.Sent[0])), Is.Empty);
    }

    [Test]
    public void 천_건이_찬_뒤_복구하면서_일부가_실패해도_더_빠지거나_겹치지_않는다()
    {
        _repository.Respond = _ => throw new RequestFailedException(RequestFailure.Transient, null);
        Record(1000);
        _repository.Sent.Clear();

        var saved = new List<string>();
        int count = 0;
        _repository.Respond = request =>
        {
            // 처음 세 묶음은 첫 건이 한 번씩 일시 실패한다.
            bool isFailing = Ids(request).Length == 30 && ++count <= 3;
            saved.AddRange(Ids(request).Skip(isFailing ? 1 : 0));
            return Reply(request, index => isFailing && index == 0 ? "retry" : "saved");
        };
        Flush();
        Assert.That(Sizes().Take(7), Is.EqualTo(new[] { 30, 1, 30, 1, 30, 1, 30 }));
        Assert.That(saved.Count, Is.EqualTo(1000));
        Assert.That(saved, Is.Unique);
        Assert.That(_events.WaitingCount, Is.EqualTo(0));
    }

    // 이전 묶음의 늦은 결과가 무엇이든 새 참여나 새 계정의 수집을 건드리지 않아야 한다.
    [Test]
    public void 전송_중에_철회하거나_계정이_바뀌면_늦은_결과가_새_기록에_영향을_주지_않는다(
        [Values("retry", "lost", RpcErrorCode.AccessDenied)] string outcome, [Values] bool isSwitched)
    {
        _repository.Gate = new UniTaskCompletionSource();
        _repository.Respond = request =>
        {
            _repository.Respond = Save;
            return outcome switch
            {
                "retry" => Reply(request, _ => "retry"),
                "lost" => throw new RequestFailedException(RequestFailure.Transient, null),
                _ => new RpcResponseDto<AnalyticsReceiptDto> { ErrorCode = outcome }
            };
        };
        Record(35);
        if (isSwitched)
        {
            _player.SessionId = "session-2";
            _player.Profile.LoginId = "tester2";
            _consent.SignIn();
        }
        else
        {
            Choose(false);
            Choose(true);
        }

        Record(30);
        Assert.That(Sizes(), Is.EqualTo(new[] { 30 }));
        _repository.Gate.TrySetResult();
        Assert.That(Sizes(), Is.EqualTo(new[] { 30, 30 }));
        Assert.That(Ids(_repository.Sent[1]).Intersect(Ids(_repository.Sent[0])), Is.Empty);
        Assert.That(_repository.Sent[1].SessionId, Is.EqualTo(_player.SessionId));
        Assert.That(_consent.IsCollecting, Is.True);
        Assert.That(_events.WaitingCount, Is.EqualTo(0));
    }

    [Test]
    public void 서버가_다시_보내도_같은_오류로_답하면_그_묶음만_버리고_다음_묶음을_보낸다()
    {
        _repository.Respond = _ => throw new RequestFailedException(RequestFailure.Unexpected, null);
        Record(30);
        Assert.That(Sizes(), Is.EqualTo(new[] { 30 }));
        Assert.That(_events.WaitingCount, Is.EqualTo(0));

        _repository.Respond = Save;
        Record(30);
        Assert.That(_repository.Sent[1], Is.Not.SameAs(_repository.Sent[0]));
        Assert.That(_consent.IsCollecting, Is.True);
    }

    [TestCase(true)]
    [TestCase(false)]
    public void 다시_보내기를_기다리는_동안_철회하면_재참여해도_새_이벤트만_보낸다(bool isLost)
    {
        _repository.Respond = request => isLost
            ? throw new RequestFailedException(RequestFailure.Transient, null)
            : Reply(request, _ => "retry");
        _delay = new UniTaskCompletionSource();
        Record(35);
        string[] old = Ids(_repository.Sent.Single());
        Choose(false);
        Record(10);
        Assert.That(_events.WaitingCount, Is.EqualTo(0));
        Choose(true);
        Record(30);

        _repository.Respond = Save;
        _delay.TrySetResult();
        Assert.That(Sizes(), Is.EqualTo(new[] { 30, 30 }));
        Assert.That(Ids(_repository.Sent[1]).Intersect(old), Is.Empty);
        Assert.That(_repository.Sent[1].Payload.GetProperty("participation_sequence").GetInt32(), Is.EqualTo(2));
        Assert.That(_events.WaitingCount, Is.EqualTo(0));
    }

    [TestCase(false)]
    [TestCase(true)]
    public void 한_건만_재전송하는_중에_철회하면_늦은_재시도_지시와_이전_잔여_전송을_버린다(bool rejoin)
    {
        var late = new UniTaskCompletionSource();
        _repository.Respond = request =>
        {
            _repository.Gate = late;
            _repository.Respond = retry => Reply(retry, _ => "retry");
            return Reply(request, index => index == 7 ? "retry" : "saved");
        };
        Record(35);
        Assert.That(Sizes(), Is.EqualTo(new[] { 30, 1 }));
        Assert.That(Ids(_repository.Sent[1]).Single(), Is.EqualTo(Ids(_repository.Sent[0])[7]));
        Assert.That(_events.WaitingCount, Is.EqualTo(6));
        Flush();
        Choose(false);
        Record(30);
        Assert.That(_events.WaitingCount, Is.Zero);
        if (rejoin)
        {
            Choose(true);
            Record(1);
        }

        late.TrySetResult();
        Assert.That(Sizes(), Is.EqualTo(new[] { 30, 1 }));
        Assert.That(_events.WaitingCount, Is.EqualTo(rejoin ? 1 : 0));
        _repository.Respond = Save;
        Flush();
        Assert.That(_events.WaitingCount, Is.Zero);
        if (rejoin)
        {
            var current = _repository.Sent[2];
            Assert.That(Events(current).Single().GetProperty("event_sequence").GetInt64(), Is.EqualTo(36));
            Assert.That(current.Payload.GetProperty("participation_sequence").GetInt32(), Is.EqualTo(2));
        }
        else
        {
            Assert.That(_repository.Sent.Count, Is.EqualTo(2));
        }
    }

    // 서버는 이벤트 ID로 중복을 막는다. 저장한 뒤 응답만 잃은 경우를 섞어도 빠지거나 겹치지 않아야 한다.
    [Test]
    public void 유실과_일시_실패가_섞여도_모든_이벤트가_한_번씩_저장된다()
    {
        for (int seed = 0; seed < 30; seed++)
        {
            SetUp();
            var random = new System.Random(seed);
            var saved = new List<string>();
            _repository.Respond = request =>
            {
                int outcome = random.Next(4);
                if (outcome == 0)
                {
                    throw new RequestFailedException(RequestFailure.Transient, null);
                }

                string[] ids = Ids(request);
                bool[] fails = ids.Select(_ => outcome == 1 && random.Next(10) == 0).ToArray();
                saved.AddRange(ids.Where((id, index) => !fails[index] && !saved.Contains(id)));
                return outcome == 2
                    ? throw new RequestFailedException(RequestFailure.Transient, null)
                    : Reply(request, index => fails[index] ? "retry" : "saved");
            };
            for (int i = 0; i < 20; i++)
            {
                Record(random.Next(1, 45));
                if (random.Next(5) == 0)
                {
                    Flush();
                }
            }

            _repository.Respond = request =>
            {
                saved.AddRange(Ids(request).Except(saved).ToArray());
                return Save(request);
            };
            Flush();
            Assert.That(_events.WaitingCount, Is.EqualTo(0), $"seed {seed}");
            string[] created = _repository.Sent.SelectMany(Ids).Distinct().ToArray();
            Assert.That(saved, Is.EquivalentTo(created), $"seed {seed}");
            long last = _repository.Sent.SelectMany(Events).Max(sent => sent.GetProperty("event_sequence").GetInt64());
            Assert.That(saved.Count, Is.EqualTo(last), $"seed {seed}");
        }
    }

    [Test]
    public void 분석_전송의_제한_시간은_십오_초다()
    {
        Assert.That(RequestPolicy.GetLimit("submit_events"), Is.EqualTo(TimeSpan.FromSeconds(15)));
    }

    [UnityTest]
    public IEnumerator 제한_시간이_지나면_늦은_응답을_기다리지_않고_다시_보낸다()
    {
        return UniTask.ToCoroutine(async () =>
        {
            var late = new UniTaskCompletionSource<RpcResponseDto<string>>();
            int count = 0;
            var requests = new AnalyticsRequestManager(_ => UniTask.CompletedTask);
            RpcResponseDto<string> response = await requests.SendAsync(TimeSpan.FromMilliseconds(100), () =>
            {
                count++;
                return count == 1 ? late.Task : UniTask.FromResult(new RpcResponseDto<string> { Success = true, Result = "second" });
            }, () => true);
            late.TrySetResult(new RpcResponseDto<string> { Success = true, Result = "late" });
            Assert.That((count, response.Result), Is.EqualTo((2, "second")));
        });
    }

    [TestCase("OnApplicationFocus", false, 2)]
    [TestCase("OnApplicationPause", true, 2)]
    [TestCase("OnApplicationQuit", null, 1)]
    public void 탭을_떠나거나_끝낼_때_서른_건이_안_돼도_남은_것을_보낸다(string message, object argument, int expected)
    {
        var instance = new GameObject();
        try
        {
            var binder = instance.AddComponent<AnalyticsFlushBinder>();
            const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;
            typeof(AnalyticsFlushBinder).GetField("_flushAnalyticsUseCase", Flags).SetValue(binder, new FlushAnalyticsUseCase(_events));
            Record(1);
            object[] arguments = argument == null ? null : new[] { argument };
            typeof(AnalyticsFlushBinder).GetMethod(message, Flags).Invoke(binder, arguments);
            // 탭 이탈은 그 기록까지 함께 보낸다.
            Assert.That(Sizes(), Is.EqualTo(new[] { expected }));
            Assert.That(_events.WaitingCount, Is.EqualTo(0));
        }
        finally
        {
            Object.DestroyImmediate(instance);
        }
    }

    [Test]
    public void 보내는_중에_끝내면_응답을_받은_뒤_남은_것까지_보낸다()
    {
        _repository.Gate = new UniTaskCompletionSource();
        Record(35);
        _events.FlushAsync().Forget();
        Assert.That(Sizes(), Is.EqualTo(new[] { 30 }));
        _repository.Gate.TrySetResult();
        Assert.That(Sizes(), Is.EqualTo(new[] { 30, 5 }));
    }

    [TestCase("declined")]
    [TestCase("rejoined")]
    [TestCase("switched")]
    [TestCase("unchanged")]
    public void 인증_갱신_뒤에는_같은_참여가_유지된_묶음만_다시_보낸다(string change)
    {
        var rpc = new FakeRpcRepository { Failure = RequestFailure.Unauthorized };
        AuthManager auth = Connect(rpc, new RequestStatusManager());
        var refresh = HoldRefresh(auth);
        Record(30);
        Assert.That(rpc.Batches.Count, Is.EqualTo(1));
        rpc.Failure = null;
        if (change != "unchanged")
        {
            _events.FlushAsync().Forget();
        }

        if (change == "switched")
        {
            _player.SessionId = "next";
            _player.Profile.LoginId = "other";
            _consent.SignIn();
        }
        else if (change != "unchanged")
        {
            Choose(false);
            if (change == "rejoined")
            {
                Choose(true);
            }
        }

        Record(1);
        refresh.TrySetResult();
        Assert.That(rpc.Batches.Count, Is.EqualTo(change == "unchanged" ? 2 : 1));
        Assert.That(rpc.Batches.Last(), Is.SameAs(rpc.Batches.First()));
        Assert.That(_events.WaitingCount, Is.EqualTo(change == "declined" ? 0 : 1));
    }

    [Test]
    public void 인증_갱신_전에_참여를_거절하면_앞선_참여_요청을_다시_보내지_않는다()
    {
        _player.Analytics.ParticipationStatus = "pending";
        var rpc = new FakeRpcRepository { Failure = RequestFailure.Unauthorized };
        AuthManager auth = Connect(rpc, new RequestStatusManager());
        var refresh = HoldRefresh(auth);
        UniTask<bool> acceptance = _consent.ChooseAsync(true);
        rpc.Failure = null;
        Choose(false);
        refresh.TrySetResult();
        Assert.That(acceptance.GetAwaiter().GetResult(), Is.False);
        Record(30);
        Flush();
        Assert.That(rpc.Choices, Is.EqualTo(new[] { "accepted", "declined" }));
        Assert.That(_consent.Status, Is.EqualTo(AnalyticsParticipation.Declined));
        Assert.That(rpc.Batches, Is.Empty);
    }

    [Test]
    public void 이전_계정의_늦은_인증_오류가_새_계정의_전송을_갱신_대기로_막지_않는다()
    {
        var rpc = new FakeRpcRepository { Late = new UniTaskCompletionSource<RpcResponseDto<AnalyticsReceiptDto>>() };
        AuthManager auth = Connect(rpc, new RequestStatusManager());
        var refresh = HoldRefresh(auth);
        Record(30);
        _player.SessionId = "next";
        _player.Profile.LoginId = "other";
        _consent.SignIn();
        Record(30);
        var late = rpc.Late;
        rpc.Late = null;
        late.TrySetException(new RequestFailedException(RequestFailure.Unauthorized, null));
        Assert.That(rpc.Batches.Select(batch => batch.SessionId), Is.EqualTo(new[] { "session", "next" }));
        Assert.That(_events.WaitingCount, Is.Zero);
        refresh.TrySetResult();
        Assert.That(rpc.Batches.Count, Is.EqualTo(2));
    }

    [Test]
    public void 다음_묶음은_앞선_묶음과_별개로_세_번까지_재시도한다()
    {
        _repository.Gate = new UniTaskCompletionSource();
        _repository.Respond = request => Reply(request, _ => _repository.Sent.Count % 4 == 0 ? "saved" : "retry");
        Record(60);
        _repository.Gate.TrySetResult();
        Assert.That(_repository.Sent.Count, Is.EqualTo(8));
        Assert.That(_events.WaitingCount, Is.Zero);
    }

    [Test]
    public void 누락과_중복과_다른_ID가_섞여도_명시된_일시_실패만_원래_순서로_보낸다()
    {
        _repository.Respond = request =>
        {
            _repository.Respond = Save;
            var response = Reply(request, index => index == 3 || index == 8 ? "retry" : "saved");
            var receipts = response.Result.Events;
            receipts.Add(receipts[3]);
            receipts[4].EventId = null;
            receipts.RemoveAt(6);
            receipts.Add(new AnalyticsEventReceiptDto { EventId = "other", Status = "retry" });
            receipts.Add(new AnalyticsEventReceiptDto { Status = "retry" });
            receipts.Reverse();
            return response;
        };
        Record(30);
        Assert.That(Sizes(), Is.EqualTo(new[] { 30, 2 }));
        string[] ids = Ids(_repository.Sent[0]);
        Assert.That(Ids(_repository.Sent[1]), Is.EqualTo(new[] { ids[3], ids[8] }));
        Assert.That(_events.WaitingCount, Is.Zero);
    }

    [TestCase("saved")]
    [TestCase("duplicate")]
    [TestCase("rejected")]
    public void 같은_ID의_확정_결과는_순서와_무관하게_재시도보다_우선한다(string status)
    {
        _repository.Respond = request =>
        {
            _repository.Respond = Save;
            var response = Reply(request, index => index < 3 ? "retry" : "saved");
            var receipts = response.Result.Events;
            receipts.Add(new AnalyticsEventReceiptDto { EventId = receipts[0].EventId, Status = status });
            receipts.Insert(0, new AnalyticsEventReceiptDto { EventId = receipts[1].EventId, Status = status });
            return response;
        };
        Record(30);
        Assert.That(Sizes(), Is.EqualTo(new[] { 30, 1 }));
        Assert.That(Ids(_repository.Sent[1]).Single(), Is.EqualTo(Ids(_repository.Sent[0])[2]));
        Assert.That(_events.WaitingCount, Is.Zero);
    }

    [Test]
    public void 빈_항목이_섞인_응답에서도_일시_실패한_이벤트만_다시_보낸다()
    {
        _repository.Respond = request =>
        {
            _repository.Respond = Save;
            var response = Reply(request, index => index == 1 ? "retry" : "saved");
            response.Result.Events[0] = null;
            return response;
        };
        Record(30);
        Assert.That(Sizes(), Is.EqualTo(new[] { 30, 1 }));
        Assert.That(Ids(_repository.Sent[1]).Single(), Is.EqualTo(Ids(_repository.Sent[0])[1]));
    }

    [Test]
    public void 분석이_불러오기_모드를_읽지_못해도_게임_요청은_그대로_처리한다()
    {
        var rpc = new FakeRpcRepository();
        var status = new RequestStatusManager();
        AuthManager auth = Connect(rpc, status);
        var game = new GameRequestManager(rpc, auth, new RequestManager(status), new RunVersion());
        var network = new AnalyticsNetworkManager(_events, _consent, status, () => 0, () => DateTime.UtcNow);
        game.AttemptStarted = network.StartAttempt;
        foreach (object payload in new object[] { null, new { mode = 1 } })
        {
            var result = game.EnterAsync<JsonElement>("load_game", null, null, payload).GetAwaiter().GetResult();
            Assert.That(result.Success, Is.True);
            Assert.That(status.IsInputLocked, Is.False);
        }

        Flush();
        Assert.That(Events(rpc.Batches.Single()).Select(item => item.GetProperty("event_type").GetString()),
            Is.EqualTo(new[] { "network_request", "network_request" }));
    }

    [Test]
    public void 게임_응답으로_서른_건이_되어_분석만_인증_거절돼도_확정된_게임_저장은_유지한다()
    {
        var rpc = new FakeRpcRepository { Late = new UniTaskCompletionSource<RpcResponseDto<AnalyticsReceiptDto>>() };
        var status = new RequestStatusManager();
        AuthManager auth = Connect(rpc, status);
        var version = new RunVersion();
        version.Start("run", 1);
        var game = new GameRequestManager(rpc, auth, new RequestManager(status), version);
        var network = new AnalyticsNetworkManager(_events, _consent, status, () => 0, () => DateTime.UtcNow);
        game.AttemptStarted = network.StartAttempt;
        int interruptions = 0;
        game.Interrupted += () => interruptions++;

        Record(29);
        Assert.That(game.SendAsync<JsonElement>("enhance_equipment", null).GetAwaiter().GetResult().Success, Is.True);
        Assert.That(Events(rpc.Batches.Single()).Last().GetProperty("event_type").GetString(), Is.EqualTo("network_request"));
        Record(1);
        rpc.Late.TrySetResult(new RpcResponseDto<AnalyticsReceiptDto> { ErrorCode = RpcErrorCode.AuthRequired });
        Assert.That(_consent.IsCollecting, Is.False);
        Assert.That(_events.WaitingCount, Is.Zero);
        Assert.That(game.SendBackgroundAsync("update_play_state", null).GetAwaiter().GetResult(), Is.True);
        Assert.That((version.RunId, version.SaveVersion), Is.EqualTo(("run", (long?)2)));
        Assert.That(status.IsInputLocked, Is.False);
        Assert.That(auth.Player, Is.SameAs(_player));
        Assert.That(interruptions, Is.Zero);
        Assert.That(rpc.Batches.Count, Is.EqualTo(1));
    }

    [Test]
    public void 분석이_재시도를_기다려도_게임_저장과_버전_갱신은_끝난다()
    {
        var rpc = new FakeRpcRepository { Failure = RequestFailure.Transient };
        var status = new RequestStatusManager();
        AuthManager auth = Connect(rpc, status);
        var version = new RunVersion();
        version.Start("run", 1);
        var game = new GameRequestManager(rpc, auth, new RequestManager(status), version);
        var network = new AnalyticsNetworkManager(_events, _consent, status, () => 0, () => DateTime.UtcNow);
        game.AttemptStarted = network.StartAttempt;
        _delay = new UniTaskCompletionSource();
        Record(30);
        Assert.That(status.IsInputLocked, Is.False);
        Assert.That(game.SendBackgroundAsync("update_play_state", null).GetAwaiter().GetResult(), Is.True);
        Assert.That(version.SaveVersion, Is.EqualTo(1));
        Assert.That(game.SendAsync<JsonElement>("enhance_equipment", null).GetAwaiter().GetResult().Success, Is.True);
        Assert.That(version.SaveVersion, Is.EqualTo(2));
        Assert.That(rpc.Batches.Count, Is.EqualTo(1));

        _delay.TrySetResult();
        Assert.That(rpc.Batches.Count, Is.EqualTo(4));
        Assert.That(_events.WaitingCount, Is.EqualTo(32));
        Assert.That(status.IsInputLocked, Is.False);
        Assert.That(version.SaveVersion, Is.EqualTo(2));
        Assert.That(auth.Player, Is.SameAs(_player));
    }

    [Test]
    public void 탭_이탈_분석의_인증_갱신이_한도에_걸려도_복귀_후_저장과_강화를_계속한다()
    {
        var rpc = new FakeRpcRepository { Failure = RequestFailure.Unauthorized };
        var status = new RequestStatusManager();
        var limited = new LimitedAuthRepository();
        AuthManager auth = Connect(rpc, status, limited);
        var version = new RunVersion();
        version.Start("run", 1);
        var game = new GameRequestManager(rpc, auth, new RequestManager(status), version);
        int interruptions = 0;
        game.Interrupted += () => interruptions++;
        var flush = new FlushAnalyticsUseCase(_events);
        _delay = new UniTaskCompletionSource();
        flush.SetAway(true, 1000);
        flush.SetAway(false, 3000);
        Assert.That(limited.Refreshes, Is.EqualTo(1));
        Assert.That(game.SendBackgroundAsync("update_play_state", null).GetAwaiter().GetResult(), Is.True);
        Assert.That(game.SendAsync<JsonElement>("enhance_equipment", null).GetAwaiter().GetResult().Success, Is.True);
        Assert.That((version.RunId, version.SaveVersion), Is.EqualTo(("run", (long?)2)));
        Assert.That(auth.Player, Is.SameAs(_player));
        Assert.That(status.IsInputLocked, Is.False);
        Assert.That(interruptions, Is.Zero);

        rpc.Failure = null;
        _delay.TrySetResult();
        Flush();
        Assert.That(_events.WaitingCount, Is.Zero);
        Assert.That(rpc.Batches[1], Is.SameAs(rpc.Batches[0]));
        Assert.That(rpc.Batches.Skip(1).SelectMany(Events).Select(item => item.GetProperty("event_type").GetString()),
            Is.EqualTo(new[] { "browser_inactive", "browser_active" }));
    }

    // 인증 저장소를 호출하지 않고 이미 진행 중인 갱신을 기다리게 한다.
    private static UniTaskCompletionSource HoldRefresh(AuthManager auth)
    {
        var refresh = new UniTaskCompletionSource();
        typeof(AuthManager).GetField("_refreshing", BindingFlags.Instance | BindingFlags.NonPublic)
            .SetValue(auth, refresh.Task);
        typeof(AuthManager).GetField("_refreshOwner", BindingFlags.Instance | BindingFlags.NonPublic)
            .SetValue(auth, auth.Player);
        return refresh;
    }

    private AuthManager Connect(FakeRpcRepository rpc, RequestStatusManager status, AuthRepository authRepository = null)
    {
        var auth = new AuthManager(authRepository ?? new FakeAuthRepository(), null, new RequestManager(status));
        typeof(AuthManager).GetProperty(nameof(AuthManager.Player)).SetValue(auth, _player);
        var repository = new AnalyticsRepository(rpc, auth);
        var requests = new AnalyticsRequestManager(_ => _delay?.Task ?? UniTask.CompletedTask);
        _consent = new AnalyticsConsentManager(repository, requests, () => auth.Player);
        _events = new AnalyticsEventManager(repository, requests, _consent, () => null, () => DateTime.UtcNow);
        _consent.SignIn();
        return auth;
    }

    private class FakeAuthRepository : AuthRepository
    {
        public FakeAuthRepository() : base(null)
        {
        }

        public override DateTime? SessionExpiresAt => null;
    }

    private class LimitedAuthRepository : FakeAuthRepository
    {
        public int Refreshes { get; private set; }

        public override UniTask RefreshSessionAsync()
        {
            Refreshes++;
            return UniTask.FromException(new AuthFailureException(AuthFailure.TooManyRequests));
        }
    }

    private class FakeRpcRepository : GameRpcRepository
    {
        public FakeRpcRepository() : base(null)
        {
        }

        public RequestFailure? Failure { get; set; }
        public UniTaskCompletionSource<RpcResponseDto<AnalyticsReceiptDto>> Late { get; set; }
        public List<RpcRequestDto> Batches { get; } = new();
        public List<string> Choices { get; } = new();

        public override UniTask<RpcResponseDto<TResult>> CallAsync<TResult>(string rpcName, RpcRequestDto request)
        {
            if (rpcName == "submit_events")
            {
                Batches.Add(request);
                if (Late != null)
                {
                    return (UniTask<RpcResponseDto<TResult>>)(object)Late.Task;
                }

                if (Failure.HasValue)
                {
                    throw new RequestFailedException(Failure.Value, null);
                }

                return UniTask.FromResult((RpcResponseDto<TResult>)(object)Save(request));
            }

            if (rpcName == "update_analytics_participation")
            {
                Choices.Add(request.Payload.GetProperty("status").GetString());
                if (Choices.Last() == "accepted" && Failure.HasValue)
                {
                    throw new RequestFailedException(Failure.Value, null);
                }

                return UniTask.FromResult((RpcResponseDto<TResult>)(object)SavedChoice(request));
            }

            return UniTask.FromResult(new RpcResponseDto<TResult> { Success = true, SaveVersion = 2 });
        }
    }

    private static void Fill(AnalyticsQueue queue, int first, int count)
    {
        foreach (int id in Enumerable.Range(first, count))
        {
            queue.Add(new AnalyticsEventDto { EventId = id.ToString() });
        }
    }

    private static string[] TakeIds(AnalyticsQueue queue)
    {
        return queue.TakeBatch().Select(taken => taken.EventId).ToArray();
    }

    private void Record(int count)
    {
        for (int i = 0; i < count; i++)
        {
            _events.Record(AnalyticsEventType.InventoryOpen, null, null, null);
        }
    }

    private void Flush()
    {
        _events.FlushAsync().GetAwaiter().GetResult();
    }

    private void Choose(bool isAccepted)
    {
        Assert.That(_consent.ChooseAsync(isAccepted).GetAwaiter().GetResult(), Is.True);
    }

    private IEnumerable<int> Sizes()
    {
        return _repository.Sent.Select(request => Ids(request).Length);
    }

    private static IEnumerable<JsonElement> Events(RpcRequestDto request)
    {
        return request.Payload.GetProperty("events").EnumerateArray();
    }

    private static string[] Ids(RpcRequestDto request)
    {
        return Events(request).Select(sent => sent.GetProperty("event_id").GetString()).ToArray();
    }

    private static RpcResponseDto<AnalyticsReceiptDto> Save(RpcRequestDto request)
    {
        return Reply(request, _ => "saved");
    }

    private static RpcResponseDto<AnalyticsReceiptDto> Reply(RpcRequestDto request, Func<int, string> getStatus)
    {
        return new RpcResponseDto<AnalyticsReceiptDto>
        {
            Success = true,
            Result = new AnalyticsReceiptDto
            {
                Events = Ids(request).Select((id, index) => new AnalyticsEventReceiptDto { EventId = id, Status = getStatus(index) }).ToList()
            }
        };
    }

    private static RpcResponseDto<AnalyticsPreferenceDto> SavedChoice(RpcRequestDto request)
    {
        return new RpcResponseDto<AnalyticsPreferenceDto>
        {
            Success = true,
            Result = new AnalyticsPreferenceDto
            {
                ParticipationStatus = request.Payload.GetProperty("status").GetString(),
                NoticeVersion = AnalyticsPreference.NoticeVersion
            }
        };
    }

    private class FakeRepository : AnalyticsRepository
    {
        public FakeRepository() : base(null, null)
        {
        }

        public List<RpcRequestDto> Sent { get; } = new();
        public Func<RpcRequestDto, RpcResponseDto<AnalyticsReceiptDto>> Respond { get; set; } = Save;
        public UniTaskCompletionSource Gate { get; set; }

        public override UniTask<RpcResponseDto<AnalyticsPreferenceDto>> SaveParticipationAsync(RpcRequestDto request, Func<bool> canSend)
        {
            return UniTask.FromResult(SavedChoice(request));
        }

        public override async UniTask<RpcResponseDto<AnalyticsReceiptDto>> SubmitEventsAsync(RpcRequestDto request, Func<bool> canSend)
        {
            Sent.Add(request);
            if (Gate != null)
            {
                await Gate.Task;
            }

            return Respond(request);
        }
    }
}
