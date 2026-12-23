using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using NUnit.Framework;

public class AnalyticsConsentTests
{
    private PlayerStateDto _player;
    private FakeRepository _repository;
    private List<TimeSpan> _delays;
    private AnalyticsConsentManager _consent;

    [SetUp]
    public void SetUp()
    {
        _repository = new FakeRepository();
        _delays = new List<TimeSpan>();
        var requests = new AnalyticsRequestManager(delay =>
        {
            _delays.Add(delay);
            return UniTask.CompletedTask;
        });
        _consent = new AnalyticsConsentManager(_repository, requests, () => _player);
    }

    [TestCase(null, AnalyticsParticipation.Pending)]
    [TestCase("pending", AnalyticsParticipation.Pending)]
    [TestCase("unknown", AnalyticsParticipation.Pending)]
    [TestCase("declined", AnalyticsParticipation.Declined)]
    [TestCase("accepted", AnalyticsParticipation.Accepted)]
    public void 로그인하면_서버에_저장된_선택을_따르고_참여일_때만_수집한다(string status, AnalyticsParticipation expected)
    {
        SignIn(status);
        Assert.That(_consent.Status, Is.EqualTo(expected));
        Assert.That(_consent.IsCollecting, Is.EqualTo(expected == AnalyticsParticipation.Accepted));
        Assert.That(_repository.Sent, Is.Empty);
    }

    [TestCase("accepted")]
    [TestCase("declined")]
    public void 수집_항목이_바뀌기_전의_선택은_다시_묻고_새_안내문으로_저장한다(string status)
    {
        SignIn(status, noticeVersion: "2026-12-22");
        Assert.That(_consent.Status, Is.EqualTo(AnalyticsParticipation.Pending));
        Assert.That(_consent.IsCollecting, Is.False);
        Assert.That(_repository.Sent, Is.Empty);

        Assert.That(Run(_consent.ChooseAsync(true)), Is.True);
        Assert.That(_consent.IsCollecting, Is.True);
        Assert.That(_repository.Payload(0), Is.EqualTo(("accepted", AnalyticsPreference.NoticeVersion, 1)));
    }

    [TestCase("accepted", AnalyticsParticipation.Accepted)]
    [TestCase("declined", AnalyticsParticipation.Declined)]
    public void 수집_항목이_그대로면_안내문_버전이_달라도_다시_묻지_않는다(string status, AnalyticsParticipation expected)
    {
        SignIn(status, noticeVersion: AnalyticsPreference.ItemsVersion);
        Assert.That(_consent.Status, Is.EqualTo(expected));
        SignIn(status, "session-2", noticeVersion: "9999-12-31");
        Assert.That(_consent.Status, Is.EqualTo(expected));
    }

    // 항목 버전이 안내문 버전보다 새것이면 골라도 계속 다시 묻게 된다.
    [Test]
    public void 수집_항목의_버전은_안내문_버전보다_새것일_수_없다()
    {
        Assert.That(string.CompareOrdinal(AnalyticsPreference.ItemsVersion, AnalyticsPreference.NoticeVersion), Is.LessThanOrEqualTo(0));
    }

    [Test]
    public void 참여는_서버가_확인한_뒤에만_적용한다()
    {
        SignIn("pending");
        var response = _repository.Hold();
        UniTask<bool> choosing = _consent.ChooseAsync(true);
        Assert.That(_consent.IsCollecting, Is.False);

        response.TrySetResult(Saved("accepted"));
        Assert.That(Run(choosing), Is.True);
        Assert.That(_consent.IsCollecting, Is.True);
        Assert.That(_repository.Payload(0), Is.EqualTo(("accepted", AnalyticsPreference.NoticeVersion, 1)));
        Assert.That(_repository.Sent[0].SessionId, Is.EqualTo("session-1"));
        Assert.That(_repository.Sent[0].ExpectedVersion, Is.Null);
    }

    [Test]
    public void 철회는_응답을_기다리지_않고_바로_적용하고_저장하지_못해도_되돌리지_않는다()
    {
        SignIn("accepted");
        var response = _repository.Hold();
        UniTask<bool> choosing = _consent.ChooseAsync(false);
        Assert.That(_consent.Status, Is.EqualTo(AnalyticsParticipation.Declined));

        response.TrySetException(new RequestFailedException(RequestFailure.Unexpected, null));
        Assert.That(Run(choosing), Is.False);
        Assert.That(_consent.IsCollecting, Is.False);
    }

    [Test]
    public void 일시_오류는_같은_요청으로_세_번까지_다시_보낸다()
    {
        SignIn("pending");
        _repository.Failure = new RequestFailedException(RequestFailure.Transient, null);
        Assert.That(Run(_consent.ChooseAsync(true)), Is.False);
        Assert.That(_repository.Sent.Count, Is.EqualTo(4));
        Assert.That(new HashSet<RpcRequestDto>(_repository.Sent).Count, Is.EqualTo(1));
        Assert.That(_delays, Is.EqualTo(RequestPolicy.RetryDelays));
        Assert.That(_consent.Status, Is.EqualTo(AnalyticsParticipation.Pending));
    }

    [Test]
    public void 거절_응답과_세션_종료는_다시_보내지_않는다()
    {
        SignIn("pending");
        _repository.ErrorCode = RpcErrorCode.SessionReplaced;
        Assert.That(Run(_consent.ChooseAsync(true)), Is.False);
        _repository.Failure = new AuthFailureException(AuthFailure.SessionExpired);
        Assert.That(Run(_consent.ChooseAsync(true)), Is.False);
        Assert.That(_repository.Sent.Count, Is.EqualTo(2));
        Assert.That(_consent.Status, Is.EqualTo(AnalyticsParticipation.Pending));
    }

    [Test]
    public void 참여를_저장하는_동안_거절하면_늦은_참여_응답을_쓰지_않는다()
    {
        SignIn("pending");
        var late = _repository.Hold();
        UniTask<bool> accepting = _consent.ChooseAsync(true);
        _repository.Held = null;
        Assert.That(Run(_consent.ChooseAsync(false)), Is.True);

        late.TrySetResult(Saved("accepted"));
        Assert.That(Run(accepting), Is.False);
        Assert.That(_consent.Status, Is.EqualTo(AnalyticsParticipation.Declined));
        Assert.That(_repository.Payload(1).Item3, Is.EqualTo(2));
    }

    [Test]
    public void 계정이_바뀌면_이전_계정의_응답과_재시도를_버린다()
    {
        SignIn("pending");
        var late = _repository.Hold();
        UniTask<bool> accepting = _consent.ChooseAsync(true);
        _consent.SignOut();
        SignIn("declined", "session-2", "tester2");

        late.TrySetException(new RequestFailedException(RequestFailure.Transient, null));
        Assert.That(Run(accepting), Is.False);
        Assert.That(_repository.Sent.Count, Is.EqualTo(1));
        Assert.That(_consent.Status, Is.EqualTo(AnalyticsParticipation.Declined));
    }

    [Test]
    public void 저장하지_못한_철회는_다시_로그인할_때_먼저_적용하고_다시_보낸다()
    {
        SignIn("accepted");
        _repository.Failure = new RequestFailedException(RequestFailure.Transient, null);
        Assert.That(Run(_consent.ChooseAsync(false)), Is.False);
        _consent.SignOut();

        // 다른 계정에는 영향을 주지 않는다.
        SignIn("accepted", "session-2", "tester2");
        Assert.That(_consent.IsCollecting, Is.True);

        // 서버에는 아직 참여로 남아 있다.
        _repository.Failure = null;
        _repository.Sent.Clear();
        SignIn("accepted", "session-3");
        Assert.That(_consent.Status, Is.EqualTo(AnalyticsParticipation.Declined));
        Assert.That(_repository.Payload(0), Is.EqualTo(("declined", AnalyticsPreference.NoticeVersion, 1)));
        Assert.That(_repository.Sent[0].SessionId, Is.EqualTo("session-3"));

        // 저장했으면 더 보내지 않는다.
        SignIn("declined", "session-4");
        Assert.That(_repository.Sent.Count, Is.EqualTo(1));
    }

    [Test]
    public void 철회_실패_안내는_같은_계정에서만_다시_저장할_때까지_유지한다()
    {
        SignIn("accepted");
        var useCase = new AnalyticsConsentUseCase(_consent);
        _repository.ErrorCode = RpcErrorCode.AuthRequired;
        Assert.That(Run(useCase.ChooseAsync(false)), Is.False);
        Assert.That(useCase.DeclineSaveFailed, Is.True);
        SignIn("accepted", "second", "other");
        Assert.That(useCase.DeclineSaveFailed, Is.False);
        SignIn("accepted", "third");
        Assert.That(useCase.DeclineSaveFailed, Is.True);
        Assert.That(_consent.IsCollecting, Is.False);
        _repository.ErrorCode = null;
        Assert.That(Run(useCase.ChooseAsync(false)), Is.True);
        Assert.That(useCase.DeclineSaveFailed, Is.False);
    }

    [Test]
    public void 철회와_재참여가_모두_저장되지_않으면_재로그인해도_철회를_유지한다()
    {
        SignIn("accepted");
        _repository.Failure = new RequestFailedException(RequestFailure.Transient, null);
        Assert.That(Run(_consent.ChooseAsync(false)), Is.False);
        Assert.That(Run(_consent.ChooseAsync(true)), Is.False);
        _repository.Failure = null;
        _repository.Sent.Clear();
        SignIn("accepted", "session-2");
        Assert.That(_consent.IsCollecting, Is.False);
        Assert.That(_repository.Sent.Count, Is.EqualTo(1));
        Assert.That(_repository.Payload(0).Item1, Is.EqualTo("declined"));
    }

    [TestCase("accepted")]
    [TestCase(null)]
    public void 철회_성공_응답이_거절을_확인하지_않으면_수집을_재개하지_않는다(string status)
    {
        SignIn("accepted");
        var response = _repository.Hold();
        UniTask<bool> withdrawing = _consent.ChooseAsync(false);
        response.TrySetResult(status == null ? new RpcResponseDto<AnalyticsPreferenceDto> { Success = true } : Saved(status));
        Assert.That(Run(withdrawing), Is.False);
        Assert.That(_consent.Status, Is.EqualTo(AnalyticsParticipation.Declined));
        Assert.That(_consent.SavedSequence, Is.Zero);
        _repository.Held = null;
        SignIn("accepted", "session-2");
        Assert.That(_consent.IsCollecting, Is.False);
        Assert.That(_repository.Payload(1).Item1, Is.EqualTo("declined"));
    }

    [Test]
    public void 저장하지_못한_철회_뒤에_다시_참여하면_참여를_따른다()
    {
        SignIn("accepted");
        _repository.Failure = new RequestFailedException(RequestFailure.Transient, null);
        Run(_consent.ChooseAsync(false));
        _repository.Failure = null;
        Assert.That(Run(_consent.ChooseAsync(true)), Is.True);
        SignIn("accepted", "session-2");
        Assert.That(_consent.IsCollecting, Is.True);
    }

    [Test]
    public void 로그인이_끝나면_수집하지_않고_선택도_보내지_않는다()
    {
        SignIn("accepted");
        _player = null;
        Assert.That(_consent.IsCollecting, Is.False);
        Assert.That(Run(_consent.ChooseAsync(true)), Is.False);
        Assert.That(_repository.Sent, Is.Empty);
    }

    private void SignIn(string status, string sessionId = "session-1", string loginId = "tester1",
        string noticeVersion = AnalyticsPreference.NoticeVersion)
    {
        _player = new PlayerStateDto
        {
            SessionId = sessionId,
            Profile = new ProfileDto { LoginId = loginId },
            Analytics = new AnalyticsPreferenceDto { ParticipationStatus = status, NoticeVersion = noticeVersion }
        };
        _consent.SignIn();
    }

    private static T Run<T>(UniTask<T> task)
    {
        return task.GetAwaiter().GetResult();
    }

    private static RpcResponseDto<AnalyticsPreferenceDto> Saved(string status)
    {
        return new RpcResponseDto<AnalyticsPreferenceDto>
        {
            Success = true,
            Result = new AnalyticsPreferenceDto { ParticipationStatus = status, NoticeVersion = AnalyticsPreference.NoticeVersion }
        };
    }

    private class FakeRepository : AnalyticsRepository
    {
        public FakeRepository() : base(null, null)
        {
        }

        public List<RpcRequestDto> Sent { get; } = new();
        public UniTaskCompletionSource<RpcResponseDto<AnalyticsPreferenceDto>> Held { get; set; }
        public Exception Failure { get; set; }
        public string ErrorCode { get; set; }

        public UniTaskCompletionSource<RpcResponseDto<AnalyticsPreferenceDto>> Hold()
        {
            Held = new UniTaskCompletionSource<RpcResponseDto<AnalyticsPreferenceDto>>();
            return Held;
        }

        public (string, string, int) Payload(int index)
        {
            var payload = Sent[index].Payload;
            return (payload.GetProperty("status").GetString(), payload.GetProperty("notice_version").GetString(),
                payload.GetProperty("sequence").GetInt32());
        }

        public override UniTask<RpcResponseDto<AnalyticsPreferenceDto>> SaveParticipationAsync(RpcRequestDto request, Func<bool> canSend)
        {
            Sent.Add(request);
            if (Held != null)
            {
                return Held.Task;
            }

            if (Failure != null)
            {
                return UniTask.FromException<RpcResponseDto<AnalyticsPreferenceDto>>(Failure);
            }

            RpcResponseDto<AnalyticsPreferenceDto> response = Saved(request.Payload.GetProperty("status").GetString());
            response.Success = ErrorCode == null;
            response.ErrorCode = ErrorCode;
            return UniTask.FromResult(response);
        }
    }
}
