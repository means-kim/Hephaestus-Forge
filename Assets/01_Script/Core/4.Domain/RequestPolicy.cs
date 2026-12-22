using System;
using System.Collections.Generic;

// 요청별 제한 시간과 재시도 간격 (SYS-12 원문 §10.2~10.4)
public static class RequestPolicy
{
    public static readonly TimeSpan DelayNotice = TimeSpan.FromSeconds(1);

    public static readonly TimeSpan AuthLimit = TimeSpan.FromSeconds(10);

    public static readonly IReadOnlyList<TimeSpan> RetryDelays = new[]
    {
        TimeSpan.FromSeconds(1),
        TimeSpan.FromSeconds(2),
        TimeSpan.FromSeconds(4)
    };

    public static TimeSpan GetLimit(string rpcName)
    {
        return TimeSpan.FromSeconds(rpcName switch
        {
            "enhance_equipment" => 5,
            "enhance_final" => 5,
            "sell_equipment" => 5,
            "sell_equipment_batch" => 5,
            "purchase_relic" => 5,
            "refresh_shop" => 5,
            "load_game" => 15,
            "get_balance_rules" => 15,
            "submit_events" => 15,
            _ => 10
        });
    }
}
