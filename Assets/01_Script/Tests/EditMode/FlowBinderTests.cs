using NUnit.Framework;
using Phase = EndingSequence.Phase;

public class FlowBinderTests
{
    [TestCase("birth", true, Phase.Birth)]
    [TestCase("birth", false, Phase.Done)]
    [TestCase("ending", false, Phase.Story)]
    [TestCase("credits", false, Phase.Credits)]
    [TestCase("result", false, Phase.Done)]
    [TestCase("credits", true, Phase.Done)]
    public void OnlyLiveClearStartsBirth(string saved, bool fresh, Phase expected)
    {
        Assert.AreEqual(expected, EndingBinder.StartPhase(saved, fresh));
    }

    [TestCase(null, false)]
    [TestCase("", false)]
    [TestCase("ended", false)]
    [TestCase("new", true)]
    public void RetryNeedsAppliedNewRun(string current, bool expected)
    {
        Assert.AreEqual(expected, RunResultBinder.IsNewRun("ended", current));
    }
}
