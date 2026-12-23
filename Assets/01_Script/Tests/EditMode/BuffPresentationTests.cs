using System.Text.Json;
using NUnit.Framework;

public class BuffPresentationTests
{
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
