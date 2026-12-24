using System.Collections.Generic;

public enum GameFeelFocus
{
    None, Final, Destruction, Protection, GreatSuccess, Growth, Record
}

public sealed class GameFeelPlan
{
    // 640×360 기준 일반 강화 반동. 720p에서는 4px, 1080p에서는 6px이다.
    private const int NormalShakePixels = 2;

    public GameFeelPlan(GameFeelInput input)
    {
        Input = input;
        Focus = Select(input);
        ShakePixels = Strength();
        FollowUps = Order();
    }

    public GameFeelInput Input { get; }
    public GameFeelFocus Focus { get; }
    public IReadOnlyList<GameFeelEvent> FollowUps { get; }
    public int ShakePixels { get; }
    public float ShakeSeconds => ShakePixels == 0 ? 0 : 0.045f + (ShakePixels - 1) * 0.025f;
    // 일반 성공·실패·미끄러짐은 떨림 대신 위아래 한 번의 반동으로 구분한다.
    public bool Recoil => ShakePixels == NormalShakePixels
        && Input.Result is GameFeelResult.Success or GameFeelResult.Failure or GameFeelResult.Slip;
    public bool Zoom => Focus is GameFeelFocus.Final or GameFeelFocus.GreatSuccess
        || Input.Has(GameFeelEvent.Milestone);
    public bool Flash => Focus != GameFeelFocus.Final && (Zoom || Focus == GameFeelFocus.Growth);

    public string SoundKey => Focus == GameFeelFocus.Final ? "SE29" : Input.Result switch
    {
        GameFeelResult.Success => Input.Has(GameFeelEvent.Guaranteed) ? "SE09" : "SE02",
        GameFeelResult.GreatSuccess => "SE04",
        GameFeelResult.Failure => "SE03",
        GameFeelResult.Slip => "SE05",
        GameFeelResult.GreatFailure => "SE06",
        GameFeelResult.Destroyed => "SE07",
        GameFeelResult.Protected or GameFeelResult.Replaced => "SE08",
        _ => null
    };

    private int Strength()
    {
        if (Focus is GameFeelFocus.Final or GameFeelFocus.Destruction)
        {
            return 4;
        }
        if (Focus == GameFeelFocus.GreatSuccess || Input.Has(GameFeelEvent.Milestone))
        {
            return 3;
        }
        if (Focus == GameFeelFocus.Protection || Input.Result == GameFeelResult.GreatFailure)
        {
            return 2;
        }
        return Input.Result == GameFeelResult.None ? 0 : NormalShakePixels;
    }

    private IReadOnlyList<GameFeelEvent> Order()
    {
        var steps = new List<GameFeelEvent>();
        void Add(GameFeelEvent step)
        {
            if (Input.Has(step))
            {
                steps.Add(step);
            }
        }

        Add(GameFeelEvent.Birth);
        if (Input.Result == GameFeelResult.Destroyed)
        {
            Add(GameFeelEvent.Blessing);
        }
        Add(GameFeelEvent.Combo);
        Add(GameFeelEvent.Growth);
        Add(GameFeelEvent.Record);
        Add(GameFeelEvent.Registration);
        Add(Input.Has(GameFeelEvent.FullCodex) ? GameFeelEvent.FullCodex : GameFeelEvent.Category);
        return steps.AsReadOnly();
    }

    private static GameFeelFocus Select(GameFeelInput input)
    {
        if (input.Has(GameFeelEvent.Final))
        {
            return GameFeelFocus.Final;
        }
        if (input.Result == GameFeelResult.Destroyed)
        {
            return GameFeelFocus.Destruction;
        }
        if (input.Result is GameFeelResult.Protected or GameFeelResult.Replaced)
        {
            return GameFeelFocus.Protection;
        }
        if (input.Result == GameFeelResult.GreatSuccess)
        {
            return GameFeelFocus.GreatSuccess;
        }
        if (input.Has(GameFeelEvent.Growth | GameFeelEvent.Milestone))
        {
            return GameFeelFocus.Growth;
        }
        return input.Has(GameFeelEvent.Record) ? GameFeelFocus.Record : GameFeelFocus.None;
    }
}
