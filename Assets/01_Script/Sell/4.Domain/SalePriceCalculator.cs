using System;

// 화면에 보일 확정 판매가. 확률형 추가 보상은 넣지 않는다.
public static class SalePriceCalculator
{
    public static long Calculate(long basePrice, decimal multiplier, decimal maxMultiplier)
    {
        return (long)Math.Round(basePrice * Math.Min(multiplier, maxMultiplier), MidpointRounding.AwayFromZero);
    }
}
