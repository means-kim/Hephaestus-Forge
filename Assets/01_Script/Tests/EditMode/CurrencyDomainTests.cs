using System.Linq;
using NUnit.Framework;

// 재화 표시와 판단 규칙을 확인한다.
public class CurrencyDomainTests
{
    [TestCase(0, "0 G")]
    [TestCase(1_000, "1,000 G")]
    [TestCase(9_999, "9,999 G")]
    [TestCase(10_000, "1.00만 G")]
    [TestCase(10_099, "1.00만 G")]
    [TestCase(125_000, "12.50만 G")]
    [TestCase(10_000_000, "1,000.00만 G")]
    [TestCase(99_999_999, "9,999.99만 G")]
    [TestCase(100_000_000, "1.00억 G")]
    [TestCase(123_456_789, "1.23억 G")]
    [TestCase(99_999_999_999, "999.99억 G")]
    [TestCase(long.MaxValue, "92,233,720,368.54억 G")]
    public void GoldFormatter_단위를_바꾸고_둘째_자리에서_버린다(long gold, string expected)
    {
        Assert.That(GoldFormatter.Format(gold), Is.EqualTo(expected));
    }

    [TestCase(0, "0")]
    [TestCase(999, "999")]
    [TestCase(1_250, "1,250")]
    public void EtherFormatter_정수로_표시한다(long ether, string expected)
    {
        Assert.That(EtherFormatter.Format(ether), Is.EqualTo(expected));
    }

    [TestCase(99, 100, false, GoldState.Insufficient)]
    [TestCase(100, 100, false, GoldState.Warning)]
    [TestCase(499, 100, false, GoldState.Warning)]
    [TestCase(500, 100, false, GoldState.Normal)]
    [TestCase(0, 100, true, GoldState.Free)]
    public void GoldStateJudge_무료_부족_주의_정상_순서로_정한다(long gold, long cost, bool isFree, GoldState expected)
    {
        Assert.That(GoldStateJudge.Judge(gold, cost, isFree, 5), Is.EqualTo(expected));
    }

    [Test]
    public void CanSpend_표시가_같아도_원본_정수로_판단한다()
    {
        var balance = new CurrencyBalance(new CurrencySnapshotDto { Gold = 10_050, Ether = 3 });

        Assert.That(balance.CanSpend(CurrencyType.Gold, 10_050), Is.True);
        Assert.That(balance.CanSpend(CurrencyType.Gold, 10_051), Is.False);
        Assert.That(balance.CanSpend(CurrencyType.Ether, 3), Is.True);
        Assert.That(balance.CanSpend(CurrencyType.Ether, 4), Is.False);
    }

    [Test]
    public void GoldCounter_세는_도중_바뀌면_최신_값으로_이어_센다()
    {
        var counter = new GoldCounter(1);
        counter.Jump(0);
        counter.MoveTo(1_000);
        counter.Tick(0.5f);
        Assert.That(counter.Shown, Is.EqualTo(500));

        counter.MoveTo(700);
        counter.Tick(0.5f);
        Assert.That(counter.Shown, Is.EqualTo(600));

        counter.MoveTo(100);
        Assert.That(counter.Shown, Is.EqualTo(100));
        Assert.That(counter.IsCounting, Is.False);
    }

    [Test]
    public void GoldCounter_끝나면_정확한_값이다()
    {
        var counter = new GoldCounter(1);
        counter.MoveTo(99_999_999_999);
        counter.Tick(2);

        Assert.That(counter.Shown, Is.EqualTo(99_999_999_999));
    }

    [Test]
    public void NoticePolicy_같은_알림은_시간만_갱신한다()
    {
        var policy = new CurrencyNoticePolicy();
        Assert.That(policy.Show(new CurrencyNotice(CurrencyNoticeType.GoldInsufficient), 1.5f), Is.True);
        policy.Tick(1);
        Assert.That(policy.Show(new CurrencyNotice(CurrencyNoticeType.GoldInsufficient), 1.5f), Is.False);

        Assert.That(policy.Tick(1), Is.False);
        Assert.That(policy.Notices.Count, Is.EqualTo(1));
        Assert.That(policy.Tick(1), Is.True);
        Assert.That(policy.Notices, Is.Empty);
    }

    [Test]
    public void NoticePolicy_해소된_재화의_부족_알림만_지운다()
    {
        var policy = new CurrencyNoticePolicy();
        policy.Show(new CurrencyNotice(CurrencyNoticeType.GoldInsufficient), 1);
        policy.Show(new CurrencyNotice(CurrencyNoticeType.EtherInsufficient), 1);
        policy.Show(new CurrencyNotice(CurrencyNoticeType.GoldOverflow, 5), 1);

        policy.ClearShortage(CurrencyType.Gold);

        Assert.That(
            policy.Notices.Select(notice => notice.Type),
            Is.EqualTo(new[] { CurrencyNoticeType.EtherInsufficient, CurrencyNoticeType.GoldOverflow }));
    }
}
