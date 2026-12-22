using NUnit.Framework;

// 지난 응답이 화면을 되돌리지 않는지 확인한다.
public class RunVersionTests
{
    [TestCase("run", 153, true, 153)]
    [TestCase("run", 152, false, 152)]
    [TestCase("run", 151, false, 152)]
    [TestCase("old-run", 153, false, 152)]
    public void TryAdvance_현재_회차의_더_높은_버전만_적용한다(
        string requestRunId, long saveVersion, bool expected, long expectedVersion)
    {
        var runVersion = new RunVersion();
        runVersion.Start("run", 152);

        Assert.That(runVersion.TryAdvance(requestRunId, saveVersion), Is.EqualTo(expected));
        Assert.That(runVersion.SaveVersion, Is.EqualTo(expectedVersion));
    }

    [Test]
    public void TryAdvance_저장이_없으면_첫_버전을_적용한다()
    {
        var runVersion = new RunVersion();

        Assert.That(runVersion.TryAdvance(null, 1), Is.True);
        Assert.That(runVersion.SaveVersion, Is.EqualTo(1));
    }
}
