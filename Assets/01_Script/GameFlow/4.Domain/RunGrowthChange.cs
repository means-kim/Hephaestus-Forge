public readonly struct RunGrowthChange
{
    public RunGrowthChange(decimal before, decimal next)
    {
        Before = before;
        Next = next;
    }

    public decimal Before { get; }
    public decimal Increase => Next - Before;
    public decimal Next { get; }
}
