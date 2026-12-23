using NUnit.Framework;

public class SynergyActivationFrameTests
{
    [TestCase(1.5f)]
    [TestCase(0.5f)]
    [TestCase(0.3f)]
    public void StagesFollowCompletionOrder(float duration)
    {
        var dim = new SynergyActivationFrame(duration * 0.05f, duration);
        Assert.That(dim.Overlay, Is.EqualTo(0.5f).Within(0.001f));
        Assert.That(dim.Glow, Is.Zero);

        var slots = new SynergyActivationFrame(duration * 0.2f, duration);
        Assert.That(slots.Glow, Is.Positive);
        Assert.That(slots.Wave, Is.Zero);

        var wave = new SynergyActivationFrame(duration * 0.27f, duration);
        Assert.That(wave.Wave, Is.Positive);
        Assert.That(wave.Title, Is.Zero);

        var title = new SynergyActivationFrame(duration / 3f, duration);
        Assert.That(title.Title, Is.Positive);
        Assert.That(title.AccentStarted, Is.False);

        var peak = new SynergyActivationFrame(duration * 0.6f, duration);
        Assert.That(peak.Title, Is.EqualTo(1f));
        Assert.That(peak.AccentStarted, Is.True);
        Assert.That(peak.AccentFinished, Is.False);

        var fade = new SynergyActivationFrame(duration * 0.8f, duration);
        Assert.That(fade.AccentFinished, Is.True);
        Assert.That(fade.Title, Is.InRange(0.01f, 0.99f));
        Assert.That(fade.Overlay, Is.EqualTo(1f));

        var restore = new SynergyActivationFrame(duration * 0.95f, duration);
        Assert.That(restore.Title, Is.Zero);
        Assert.That(restore.Glow, Is.Zero);
        Assert.That(restore.Overlay, Is.EqualTo(0.5f).Within(0.001f));
    }

    [TestCase(0f)]
    [TestCase(1.5f)]
    [TestCase(2f)]
    public void FinishedFrameIsHidden(float elapsed)
    {
        var frame = new SynergyActivationFrame(elapsed, elapsed == 0f ? 0f : 1.5f);
        Assert.That(frame.Overlay, Is.Zero);
        Assert.That(frame.Title, Is.Zero);
        Assert.That(frame.Glow, Is.Zero);
    }
}
