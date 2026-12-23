using NUnit.Framework;

public class ForgeMusicMixTests
{
    [TestCase(1, 0)]
    [TestCase(2, 0)]
    [TestCase(3, 0)]
    [TestCase(4, 2)]
    [TestCase(5, 1)]
    [TestCase(6, 2)]
    [TestCase(7, 2)]
    [TestCase(8, -1)]
    public void ForgeAmbienceSelectsOneLoopOrSilence(int stage, int expected)
    {
        Assert.That(ForgeAmbience.Slot(stage), Is.EqualTo(expected));
    }

    [Test]
    public void LyreOnlyDoesNotRestartAtHigherStages()
    {
        var clips = new string[] { "MU02_01_Lyre", null, null, null, null, null, null, null };
        CollectionAssert.AreEqual(new[] { 0 }, ForgeMusicMix.UniqueSlots(clips));
        var mix = new ForgeMusicMix();
        Assert.IsTrue(mix.Show(1, false));
        for (int stage = 1; stage <= 8; stage++)
        {
            Assert.IsFalse(mix.Show(stage, true));
            mix.Advance(0.72f);
            Assert.AreEqual(1, mix.Level(0));
            Assert.IsFalse(mix.IsFading);
        }
    }

    [Test]
    public void MissingAndDuplicateClipsKeepOriginalSlots()
    {
        var clips = new[] { null, "a", "a", null, "b", null, "b", "c", "extra" };
        CollectionAssert.AreEqual(new[] { 1, 4, 7 }, ForgeMusicMix.UniqueSlots(clips));
        CollectionAssert.IsEmpty(ForgeMusicMix.UniqueSlots(new string[8]));
        CollectionAssert.IsEmpty(ForgeMusicMix.UniqueSlots(new string[0]));
    }

    [Test]
    public void ReusingClipBufferRechecksMissingAndDuplicateLayers()
    {
        var clips = new[] { "a", "a", null, "b" };
        Assert.IsFalse(ForgeMusicMix.FirstClip(clips, 1));
        Assert.IsFalse(ForgeMusicMix.FirstClip(clips, 2));
        clips[0] = null;
        clips[2] = "b";
        Assert.IsTrue(ForgeMusicMix.FirstClip(clips, 1));
        Assert.IsTrue(ForgeMusicMix.FirstClip(clips, 2));
        Assert.IsFalse(ForgeMusicMix.FirstClip(clips, 3));
    }

    [Test]
    public void JumpAndRepeatedNotificationsKeepCurrentFade()
    {
        var mix = new ForgeMusicMix();
        mix.Show(1, false);
        Assert.IsFalse(mix.Show(4, true));
        mix.Advance(0.36f);
        Assert.AreEqual(0.5f, mix.Level(3));
        Assert.IsFalse(mix.Show(4, true));
        Assert.IsFalse(mix.Show(7, true));
        Assert.AreEqual(0.5f, mix.Level(3));
        mix.Advance(0.36f);
        Assert.AreEqual(1, mix.Level(3));
        Assert.AreEqual(0.5f, mix.Level(6));
        Assert.AreEqual(0, mix.Level(7));
        mix.Advance(1);
        Assert.IsFalse(mix.IsFading);
        Assert.AreEqual(1, mix.Level(6));
    }

    [Test]
    public void RestoreIsImmediateAndLeavingClearsEveryLayer()
    {
        var mix = new ForgeMusicMix();
        Assert.IsTrue(mix.Show(7, false));
        Assert.AreEqual(1, mix.Level(6));
        Assert.AreEqual(0, mix.Level(7));
        mix.Show(8, true);
        mix.Advance(0.2f);
        Assert.IsFalse(mix.Show(1, false));
        Assert.AreEqual(0, mix.Level(7));
        Assert.IsFalse(mix.IsFading);
        mix.Stop();
        mix.Stop();
        for (int slot = 0; slot < ForgeMusicMix.LayerCount; slot++)
        {
            Assert.AreEqual(0, mix.Level(slot));
        }
        Assert.IsTrue(mix.Show(1, false));
        Assert.AreEqual(1, mix.Level(0));
    }

    [TestCase(0)]
    [TestCase(9)]
    public void InvalidStageDoesNotChangeMix(int stage)
    {
        var mix = new ForgeMusicMix();
        mix.Show(1, false);
        Assert.Throws<System.ArgumentOutOfRangeException>(() => mix.Show(stage, true));
        Assert.AreEqual(1, mix.Level(0));
        Assert.IsFalse(mix.IsFading);
    }
}
