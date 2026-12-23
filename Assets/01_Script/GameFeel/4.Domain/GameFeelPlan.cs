public enum GameFeelFocus
{
    None, Final, Destruction, Protection, GreatSuccess, Growth, Record
}

public sealed class GameFeelPlan
{
    public GameFeelPlan(GameFeelInput input)
    {
        Input = input;
        Focus = Select(input);
    }

    public GameFeelInput Input { get; }
    public GameFeelFocus Focus { get; }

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
