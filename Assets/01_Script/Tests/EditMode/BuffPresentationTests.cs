using System.Text.Json;
using NUnit.Framework;

public class BuffPresentationTests
{
    [TestCase(true)]
    [TestCase(false)]
    public void 회차_조회는_해당_계정의_완료만_화면에_복원하고_미전송분은_유지한다(bool special)
    {
        var manager = new BuffManager(new RequestStatusManager(), new BuffTimer(() => 0));
        var view = new BuffUseCase(manager);
        var history = manager.Presentation;
        var restored = JsonSerializer.SerializeToElement(new
        {
            buffs = new BuffStateDto[0],
            presentation_state = new { buff_normal_seen = !special, buff_special_seen = special }
        });
        history.BeginAccount();
        manager.ApplyStateChanges(restored);
        bool normalSeen = true;
        bool specialSeen = true;
        view.ReadPresentation(ref normalSeen, ref specialSeen);
        Assert.AreEqual(!special, normalSeen);
        Assert.AreEqual(special, specialSeen);
        Assert.IsNull(history.Changes());

        view.CompletePresentation(view.PresentationSession, !special);
        manager.ApplyStateChanges(restored);
        Assert.IsTrue(history.Normal && history.Special);
        Assert.AreEqual(special, history.Changes().Normal);
        Assert.AreEqual(!special, history.Changes().Special);
        history.EndAccount();
        manager.ApplyStateChanges(restored);
        Assert.IsFalse(history.Normal || history.Special);
        history.BeginAccount();
        manager.ApplyStateChanges(JsonSerializer.SerializeToElement(new { presentation_state = new { } }));
        view.ReadPresentation(ref normalSeen, ref specialSeen);
        Assert.IsFalse(normalSeen || specialSeen);
        Assert.IsNull(history.Changes());
    }

    [Test]
    public void 지원_표식은_조회_응답에서만_받고_계정마다_다시_확인한다()
    {
        var manager = new BuffManager(new RequestStatusManager(), new BuffTimer(() => 0));
        var history = manager.Presentation;
        history.Complete(history.BeginAccount(), false);
        foreach (string json in new[] { "{\"buffs\":[]}", "{\"presentation_state\":null}" })
        {
            manager.ApplyStateChanges(JsonDocument.Parse(json).RootElement);
            Assert.IsNull(history.SavableChanges());
            Assert.IsTrue(history.Changes().Normal);
        }

        JsonElement supported = JsonDocument.Parse("{\"presentation_state\":{}}").RootElement;
        manager.ApplyStateChanges(supported);
        Assert.IsTrue(history.SavableChanges().Normal);

        history.Complete(history.BeginAccount(), true);
        Assert.IsNull(history.SavableChanges());
        history.EndAccount();
        manager.ApplyStateChanges(supported);
        Assert.IsFalse(history.IsServerReady);
    }

    [Test]
    public void SaveAcknowledgesOnlySentKindAndRetryKeepsChanges()
    {
        var history = new BuffPresentationManager();
        int session = history.BeginAccount();
        history.Complete(session, false);
        var sent = history.Changes();
        Assert.AreEqual("{\"buff_normal_seen\":true}", JsonSerializer.Serialize(sent));
        Assert.IsTrue(history.Changes().Normal);
        history.Complete(session, true);
        history.Confirm(session, sent);
        Assert.AreEqual("{\"buff_special_seen\":true}", JsonSerializer.Serialize(history.Changes()));
        history.Confirm(session, history.Changes());
        history.Complete(session, true);
        Assert.IsNull(history.Changes());
    }

    [Test]
    public void LateCompletionLoadAndSaveCannotCrossAccounts()
    {
        var history = new BuffPresentationManager();
        int first = history.BeginAccount();
        history.Complete(first, true);
        var sent = history.Changes();
        history.EndAccount();
        history.Complete(first, true);
        Assert.IsNull(history.Changes());
        int second = history.BeginAccount();
        history.Complete(first, false);
        history.Confirm(first, sent);
        Assert.IsFalse(history.Normal);
        Assert.IsFalse(history.Special);
        history.Complete(second, true);
        history.Confirm(first, sent);
        Assert.IsTrue(history.Changes().Special);
    }

    [TestCase(true)]
    [TestCase(false)]
    public void ReconnectRestoresOnlyCompletedKind(bool special)
    {
        var history = new BuffPresentationManager();
        history.Complete(history.BeginAccount(), special);
        var saved = JsonSerializer.Deserialize<BuffPresentationDto>(JsonSerializer.Serialize(history.Changes()));
        history.Confirm(history.BeginAccount(), saved);
        Assert.IsNull(history.Changes());
        Assert.IsTrue(new BuffEffectPlan(1, true, special, history.Normal, history.Special).CanSkip);
        Assert.IsFalse(new BuffEffectPlan(1, true, !special, history.Normal, history.Special).CanSkip);
        Assert.IsFalse(new BuffEffectPlan(0, true, special, history.Normal, history.Special).CanSkip);
    }
}
