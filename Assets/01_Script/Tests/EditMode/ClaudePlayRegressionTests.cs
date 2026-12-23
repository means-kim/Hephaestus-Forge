using System.Reflection;
using NUnit.Framework;
using UnityEngine;

// 실제 Play 독립 검토(docs/qa/claude-play-review.md)에서 찾은 문제를 다시 만든다.
public sealed class ClaudePlayRegressionTests
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;

    // 강화 설정의 input_cooldown과 같은 값
    private const float MinimumInterval = 0.2f;

    private GameObject _root;
    private AudioClip _clip;
    private GameFeelView _view;

    [SetUp]
    public void SetUp()
    {
        _root = new GameObject("RecordSound", typeof(RectTransform));
        _clip = AudioClip.Create("Record", 480, 1, 48000, false);
        _view = _root.AddComponent<GameFeelView>();
        typeof(GameFeelView).GetField("_record", Flags).SetValue(_view, _clip);
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(_root);
        Object.DestroyImmediate(_clip);
    }

    [Test]
    public void RecordSoundPlaysAfterSingleStrike()
    {
        Strike("first", GameFeelEvent.Record);
        Advance(MinimumInterval);
        Assert.IsFalse(HasPlayedRecord, "공통 타격이 끝나기 전에 기록음이 났습니다.");
        Advance(MinimumInterval);
        Assert.IsTrue(HasPlayedRecord);
    }

    [Test]
    public void StrikeWithoutRecordStaysSilent()
    {
        Strike("first", GameFeelEvent.None);
        Advance(MinimumInterval * 3);
        Assert.IsFalse(HasPlayedRecord);
    }

    [Test]
    [Ignore("CPR-01: 다음 타격이 앞 타격의 기록음을 지운다. codex-flow가 고치면 이 줄을 지운다.")]
    public void RecordSoundSurvivesNextStrikeAtMinimumInterval()
    {
        Strike("first", GameFeelEvent.Record);
        Advance(MinimumInterval);
        Strike("second", GameFeelEvent.None);
        Advance(MinimumInterval * 3);
        Assert.IsTrue(HasPlayedRecord, "0.2초 뒤의 타격 때문에 기록음이 사라졌습니다.");
    }

    // 재생기는 기록음을 처음 낼 때만 전용 음원을 만든다.
    private bool HasPlayedRecord => typeof(GameFeelView).GetField("_recordSource", Flags).GetValue(_view) as AudioSource != null;

    private void Strike(string requestId, GameFeelEvent events)
    {
        Call("Play", new GameFeelPlan(new GameFeelInput("run", requestId, GameFeelResult.Success, events)));
    }

    private void Advance(float seconds)
    {
        for (int i = Mathf.RoundToInt(seconds / 0.02f); i > 0; i--)
        {
            Call("Advance", 0.02f, true);
        }
    }

    private void Call(string name, params object[] args) => typeof(GameFeelView).GetMethod(name, Flags).Invoke(_view, args);
}
