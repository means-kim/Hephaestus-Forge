using NUnit.Framework;

public class TutorialVisualTests
{
    [Test]
    public void WaitsForHistoryAndFirstSuccess()
    {
        var queue = new TutorialDisplayQueue();
        queue.Enqueue(new[] { "T05", "T04", "T02", "T04" });
        Assert.IsNull(queue.Current);
        queue.Load(new[] { "T02" }, false);
        Assert.IsTrue(queue.Mandatory);
        Assert.IsFalse(queue.Skip());
        Assert.IsNull(queue.Close(false));
        Assert.AreEqual("T01", queue.Close(true));
        Assert.AreEqual("T04", queue.Current);
        Assert.IsNull(queue.Close(true));
        Assert.AreEqual("T04", queue.Close(false));
        Assert.AreEqual("T05", queue.Close(false));
        Assert.IsNull(queue.Current);
    }

    [Test]
    public void SkipDiscardsUpcomingAndKeepsHelp()
    {
        var queue = new TutorialDisplayQueue();
        queue.Load(new[] { "T01" }, false);
        queue.Enqueue(new[] { "T11", "T12" });
        Assert.IsTrue(queue.Skip());
        Assert.IsNull(queue.Current);
        queue.Enqueue(new[] { "T14" });
        Assert.IsNull(queue.Current);
        var next = new TutorialDisplayQueue();
        next.Enqueue(new[] { "T02" });
        next.Load(new[] { "T01" }, true);
        Assert.IsNull(next.Current);
        Assert.IsNotEmpty(TutorialCopy.Get("T02").Hint);
    }

    [Test]
    public void HasDialogueAndInstructionForEachStep()
    {
        for (int n = 1; n <= 14; n++)
        {
            var copy = TutorialCopy.Get($"T{n:00}");
            Assert.IsNotEmpty(copy.Line);
            Assert.IsNotEmpty(copy.Hint);
        }
        Assert.IsNull(TutorialCopy.Get("T15").Line);
    }
}
