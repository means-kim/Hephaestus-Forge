using NUnit.Framework;
using Phase = EndingSequence.Phase;

public class EndingVisualTests
{
    [TestCase(0)]
    [TestCase(2)]
    [TestCase(4)]
    [TestCase(6)]
    [TestCase(10)]
    [TestCase(13)]
    [TestCase(16)]
    public void EachSentenceFadesWithoutOverlappingTheNext(float start)
    {
        float end = start + (start < 8 ? 2 : 3);
        Assert.Zero(EndingView.StoryAlpha(start));
        Assert.AreEqual(0.5f, EndingView.StoryAlpha(start + 0.2f), 0.0001f);
        Assert.AreEqual(1, EndingView.StoryAlpha(start + 1));
        Assert.AreEqual(0.5f, EndingView.StoryAlpha(end - 0.2f), 0.0001f);
        Assert.Zero(EndingView.StoryAlpha(end));
    }

    [TestCase(true)]
    [TestCase(false)]
    public void ReturningToArmedDetailNeedsAnotherRelease(bool hiddenFrame)
    {
        var sequence = new EndingSequence(Phase.Birth, true, true);
        sequence.Tick(7);
        sequence.ReadInput(false, false);
        Assert.IsTrue(sequence.Released);
        if (hiddenFrame)
        {
            sequence.TickPresentation(30, false);
        }
        else
        {
            sequence.SuspendInput();
        }
        sequence.TickPresentation(0.016f, true);
        sequence.ReadInput(true, true);
        sequence.ReadInput(true, false);
        Assert.AreEqual(Phase.Detail, sequence.Current);
        Assert.IsFalse(sequence.Released);
        sequence.ReadInput(false, false);
        sequence.ReadInput(true, true);
        Assert.AreEqual(Phase.Codex, sequence.Current);
    }

    [TestCase(20, 3)]
    [TestCase(30, 3)]
    [TestCase(30, 5)]
    [TestCase(60, 3)]
    [TestCase(60, 5)]
    public void CombinedCompletionEndsOnBoundaryAndIgnoresSecondPress(int fps, int seconds)
    {
        var sequence = new EndingSequence(Phase.Birth, true, seconds == 5);
        sequence.Tick(7);
        sequence.ReadInput(true, true);
        sequence.ReadInput(true, false);
        sequence.ReadInput(false, true);
        Assert.IsFalse(sequence.Released);
        sequence.ReadInput(false, false);
        Assert.AreEqual(Phase.Detail, sequence.Current);
        sequence.ReadInput(true, true);
        sequence.ReadInput(true, true);
        for (int i = 1; i < fps * seconds; i++)
        {
            sequence.TickPresentation(1f / fps, true);
        }
        Assert.AreEqual(Phase.Codex, sequence.Current);
        sequence.TickPresentation(1f / fps, true);
        Assert.AreEqual(Phase.Story, sequence.Current);
        Assert.AreEqual(0, sequence.Age);
        sequence.Tick(1);
        sequence.ReadInput(false, true);
        Assert.AreEqual(1, sequence.Age);
    }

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

    [TestCase(Phase.Birth)]
    [TestCase(Phase.Detail)]
    [TestCase(Phase.Codex)]
    public void HiddenOpeningPhasesDoNotAdvanceOrReadInput(Phase phase)
    {
        var sequence = new EndingSequence(phase, true, false);
        Assert.IsFalse(sequence.TickPresentation(30, false));
        Assert.AreEqual(0, sequence.Age);
        Assert.IsTrue(sequence.TickPresentation(30, true));
        Assert.AreEqual(phase, sequence.Current);
        Assert.AreEqual(0.1f, sequence.Age);
    }

    [TestCase(Phase.Story)]
    [TestCase(Phase.Credits)]
    public void BackgroundTimeAndResumeFrameCannotSkipPresentation(Phase phase)
    {
        var sequence = new EndingSequence(phase, false, false);
        sequence.Tick(16);
        sequence.TickPresentation(50, false);
        Assert.AreEqual(16, sequence.Age);
        sequence.TickPresentation(50, true);
        Assert.AreEqual(phase, sequence.Current);
        Assert.AreEqual(16.1f, sequence.Age, 0.001f);
        sequence.TickPresentation(0.02f, true);
        Assert.AreEqual(16.12f, sequence.Age, 0.001f);
    }

    [Test]
    public void ResizePreservesCreditProgress()
    {
        var sequence = new EndingSequence(Phase.Credits, false, false);
        sequence.MeasureCredits(4000, 1000);
        sequence.Tick(24);
        sequence.MeasureCredits(1000, 1000);
        Assert.AreEqual(16, sequence.Age, 0.001f);
        sequence.Tick(3);
        Assert.AreEqual(Phase.Credits, sequence.Current);
        sequence.Tick(1);
        Assert.AreEqual(Phase.Done, sequence.Current);
    }

    [TestCase(null)]
    [TestCase("플레이 테스트 참여자")]
    public void CreditsEndWithThanks(string extra)
    {
        string text = EndingCreditText.Compose("김민수", extra);
        StringAssert.Contains("김민수", text);
        StringAssert.Contains("SIL Open Font License 1.1", text);
        StringAssert.Contains("MIT", text);
        if (extra != null)
        {
            StringAssert.Contains(extra, text);
            Assert.Less(text.IndexOf(extra), text.IndexOf("제작 연도"));
        }
        StringAssert.EndsWith("플레이해 주셔서 감사합니다.</color>", text);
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
