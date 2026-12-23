using NUnit.Framework;
using Phase = EndingSequence.Phase;

public class EndingVisualTests
{
    [TestCase(false, false, 0)]
    [TestCase(true, false, 3)]
    [TestCase(true, true, 5)]
    [TestCase(false, true, 5)]
    public void RequiresReleaseAndOnlyOneCompletion(bool category, bool full, int duration)
    {
        var sequence = new EndingSequence(Phase.Birth, category, full);
        sequence.Tick(6.9f);
        Assert.AreEqual(Phase.Birth, sequence.Current);
        sequence.Tick(0.2f);
        sequence.ReadInput(true, true);
        sequence.Tick(60);
        Assert.AreEqual(Phase.Detail, sequence.Current);
        sequence.ReadInput(false, false);
        sequence.ReadInput(true, true);
        Assert.AreEqual(duration, sequence.CodexSeconds);
        if (duration > 0)
        {
            Assert.AreEqual(Phase.Codex, sequence.Current);
            sequence.Tick(duration);
        }
        Assert.AreEqual(Phase.Story, sequence.Current);
    }

    [Test]
    public void ResumeAndRepeatedInputDoNotSkipStoryOrCredits()
    {
        var sequence = new EndingSequence(Phase.Story, true, true);
        sequence.ReadInput(false, false);
        sequence.ReadInput(true, true);
        sequence.Tick(19);
        Assert.AreEqual(Phase.Story, sequence.Current);
        sequence.Tick(1);
        Assert.AreEqual(Phase.Credits, sequence.Current);
        sequence.ReadInput(true, true);
        sequence.Tick(19);
        Assert.AreEqual(Phase.Credits, sequence.Current);
        sequence.Tick(1);
        Assert.AreEqual(Phase.Done, sequence.Current);
    }

    [Test]
    public void LongCreditsHaveEnoughTravelTime()
    {
        var sequence = new EndingSequence(Phase.Credits, false, false);
        sequence.MeasureCredits(4000, 1000);
        sequence.Tick(20);
        Assert.AreEqual(Phase.Credits, sequence.Current);
        sequence.Tick(10);
        Assert.AreEqual(Phase.Done, sequence.Current);
    }

    [TestCase(0, 0)]
    [TestCase(2, 1)]
    [TestCase(4, 2)]
    [TestCase(6, 3)]
    [TestCase(8, -1)]
    [TestCase(10, 4)]
    [TestCase(13, 5)]
    [TestCase(16, 6)]
    [TestCase(19, -1)]
    public void StoryMatchesTimeline(int seconds, int expected)
    {
        Assert.AreEqual(expected, EndingSequence.StoryLine(seconds));
    }
}
