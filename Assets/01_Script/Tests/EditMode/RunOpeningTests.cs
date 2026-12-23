using NUnit.Framework;

public class RunOpeningTests
{
    [TestCase(false, 5, 0.5f, 1.5f)]
    [TestCase(true, 1, 0, 0.8f)]
    public void IgnitionMatchesOpening(bool retry, float duration, float dark, float lit)
    {
        Assert.That(RunOpeningView.Duration(retry), Is.EqualTo(duration));
        Assert.That(RunOpeningView.Heat(retry, dark), Is.Zero);
        Assert.That(RunOpeningView.Heat(retry, lit), Is.EqualTo(1));
        Assert.That(RunOpeningView.Heat(retry, (dark + lit) / 2), Is.EqualTo(0.5f).Within(0.001f));
    }
}
