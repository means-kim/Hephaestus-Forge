using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Events;

public class AnalyticsConsentViewTests
{
    private GameObject _instance;
    private FakeRepository _repository;
    private AnalyticsConsentManager _consent;
    private AnalyticsConsentView _view;
    private List<bool> _visibility;

    [SetUp]
    public void SetUp()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/02_Prefab/Analytics/AnalyticsConsent.prefab");
        _instance = Object.Instantiate(prefab);
        _repository = new FakeRepository();
        var player = new PlayerStateDto { SessionId = "session", Profile = new ProfileDto { LoginId = "tester" }, Analytics = new AnalyticsPreferenceDto() };
        _consent = new AnalyticsConsentManager(
            _repository, new AnalyticsRequestManager(_ => UniTask.CompletedTask), () => player);
        _consent.SignIn();
        _view = _instance.GetComponentInChildren<AnalyticsConsentView>(true);
        _visibility = new List<bool>();
        _instance.GetComponent<AnalyticsBinder>().VisibilityChanged += _visibility.Add;
        _view.Initialize(new AnalyticsConsentUseCase(_consent));
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(_instance);
    }

    [Test]
    public void 상세_보기만_열고_닫으면_선택_대기를_유지한다()
    {
        Assert.That(_view.gameObject.activeSelf, Is.False);
        _view.Show();
        Assert.That(Find("Card/Close").activeSelf, Is.True);
        Assert.That(GetText("Card/Status"), Does.Contain("꺼짐"));

        Click("Card/Detail");
        Assert.That(Find("Detail").activeSelf, Is.True);
        Click("Detail/Card/Close");
        Assert.That(Find("Detail").activeSelf, Is.False);
        Assert.That(_view.gameObject.activeSelf, Is.True);
        Assert.That(_consent.Status, Is.EqualTo(AnalyticsParticipation.Pending));
        Assert.That(_repository.Count, Is.EqualTo(0));
        Assert.That(_visibility, Is.EqualTo(new[] { true }));
        Click("Card/Close");
        Assert.That(_consent.Status, Is.EqualTo(AnalyticsParticipation.Pending));
        Assert.That(_repository.Count, Is.Zero);
    }

    [Test]
    public void 설정에서_참여를_켰다가_끄면_타이틀과_설정의_표시가_함께_바뀐다()
    {
        Assert.That(AnalyticsText.GetSettingsLabel(_consent.Status), Is.EqualTo("분석 참여 꺼짐"));
        _view.Show();
        Click("Card/Accept");
        _view.Show();
        Assert.That(_consent.IsCollecting, Is.True);
        Assert.That(AnalyticsText.GetSettingsLabel(_consent.Status), Is.EqualTo("분석 참여 켜짐"));
        Assert.That(GetText("Card/Status"), Does.Contain("켜짐"));
        Click("Card/Decline");
        _view.Show();
        Assert.That(_consent.IsCollecting, Is.False);
        Assert.That(AnalyticsText.GetSettingsLabel(_consent.Status), Is.EqualTo("분석 참여 꺼짐"));
        Assert.That(GetText("Card/Status"), Does.Contain("꺼짐"));
        Assert.That(_repository.Count, Is.EqualTo(2));
    }

    [TestCase("Card/Accept", AnalyticsParticipation.Accepted)]
    [TestCase("Card/Decline", AnalyticsParticipation.Declined)]
    public void 고르면_저장하고_닫으며_설정에서는_현재_상태와_닫기를_보여_준다(string button, AnalyticsParticipation expected)
    {
        _view.Show();
        _view.Show();
        Click(button);
        Assert.That(_consent.Status, Is.EqualTo(expected));
        Assert.That(_view.gameObject.activeSelf, Is.False);

        _view.Show();
        Assert.That(GetText("Card/Status"), Is.EqualTo(AnalyticsText.GetStatus(expected)));
        Click("Card/Close");
        _view.Hide();
        Assert.That(_view.gameObject.activeSelf, Is.False);
        Assert.That(_repository.Count, Is.EqualTo(1));
        Assert.That(_visibility, Is.EqualTo(new[] { true, false, true, false }));
    }

    [Test]
    public void 타이틀에서_설정을_다시_열면_늦은_저장_결과만_갱신하고_창은_닫지_않는다()
    {
        void ResolveAfterReopen(string button, bool success)
        {
            var response = new UniTaskCompletionSource<RpcResponseDto<AnalyticsPreferenceDto>>();
            _repository.Pending = response;
            Click(button);
            Click("Card/Close");
            _view.Show();
            response.TrySetResult(new RpcResponseDto<AnalyticsPreferenceDto>
            {
                Success = success,
                Result = new AnalyticsPreferenceDto
                {
                    ParticipationStatus = "declined",
                    NoticeVersion = AnalyticsPreference.NoticeVersion
                }
            });
            _repository.Pending = null;
            Assert.That(_view.gameObject.activeSelf, Is.True);
            Assert.That(_consent.IsCollecting, Is.False);
        }

        _view.Show();
        ResolveAfterReopen("Card/Accept", false);
        Assert.That(GetText("Card/Message"), Is.EqualTo(AnalyticsText.Failed));
        Click("Card/Accept");
        Assert.That(_consent.IsCollecting, Is.True);
        _view.Show();
        ResolveAfterReopen("Card/Decline", false);
        Assert.That(GetText("Card/Message"), Is.EqualTo(AnalyticsText.DeclineFailed));
        ResolveAfterReopen("Card/Decline", true);
        Assert.That(GetText("Card/Message"), Is.Empty);
    }

    [Test]
    public void 저장하지_못하면_알리고_닫을_수_있게_한다()
    {
        _repository.IsOffline = true;
        _view.Show();
        Click("Card/Accept");
        Assert.That(GetText("Card/Message"), Is.EqualTo(AnalyticsText.Failed));
        Assert.That(Find("Card/Close").activeSelf, Is.True);
        Assert.That(Get(Find("Card/Accept").GetComponent("Button"), "interactable"), Is.True);

        Click("Card/Decline");
        Assert.That(GetText("Card/Message"), Is.EqualTo(AnalyticsText.DeclineFailed));
        Assert.That(_consent.Status, Is.EqualTo(AnalyticsParticipation.Declined));
        Assert.That(_visibility, Is.EqualTo(new[] { true }));

        Click("Card/Close");
        _view.Show();
        Assert.That(GetText("Card/Message"), Is.EqualTo(AnalyticsText.DeclineFailed));
        _repository.IsOffline = false;
        Click("Card/Decline");
        _view.Show();
        Assert.That(GetText("Card/Message"), Is.Empty);
    }

    private GameObject Find(string path)
    {
        return _view.transform.Find(path).gameObject;
    }

    private string GetText(string path)
    {
        return (string)Get(Find(path).GetComponent("TextMeshProUGUI"), "text");
    }

    private void Click(string path)
    {
        ((UnityEvent)Get(Find(path).GetComponent("Button"), "onClick")).Invoke();
    }

    // 테스트 어셈블리는 UI와 TMP를 참조하지 않으므로 이름으로 읽는다.
    private static object Get(Component component, string property)
    {
        return component.GetType().GetProperty(property).GetValue(component);
    }

    private class FakeRepository : AnalyticsRepository
    {
        public FakeRepository() : base(null, null)
        {
        }

        public int Count { get; private set; }
        public bool IsOffline { get; set; }
        public UniTaskCompletionSource<RpcResponseDto<AnalyticsPreferenceDto>> Pending { get; set; }

        public override UniTask<RpcResponseDto<AnalyticsPreferenceDto>> SaveParticipationAsync(RpcRequestDto request, System.Func<bool> canSend)
        {
            Count++;
            if (Pending != null)
            {
                return Pending.Task;
            }

            if (IsOffline)
            {
                return UniTask.FromException<RpcResponseDto<AnalyticsPreferenceDto>>(
                    new RequestFailedException(RequestFailure.Transient, null));
            }

            return UniTask.FromResult(new RpcResponseDto<AnalyticsPreferenceDto>
            {
                Success = true,
                Result = new AnalyticsPreferenceDto
                {
                    ParticipationStatus = request.Payload.GetProperty("status").GetString(),
                    NoticeVersion = request.Payload.GetProperty("notice_version").GetString()
                }
            });
        }
    }
}
