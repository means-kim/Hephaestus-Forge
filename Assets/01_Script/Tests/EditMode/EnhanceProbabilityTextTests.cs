using System.Text.Json;
using NUnit.Framework;

public class EnhanceProbabilityTextTests
{
    // ENH-TC-30의 표시 구간. 실제 서버 판정과의 대조는 별도다.
    [Test]
    public void MainAndDetailKeepSixServerOutcomesSeparate()
    {
        var preview = JsonSerializer.Deserialize<EnhancePreviewDto>(@"{""steps"":[],
            ""probabilities"":{""great_success"":0.051,""success"":0.612,""failure"":0.153,
            ""slip"":0.084,""great_failure"":0.035,""destroy"":0.065}}");
        var breakdown = new ProbabilityBreakdown(preview, false);
        string main = EnhanceText.GetProbabilities(breakdown.Final, false);
        string final = EnhanceText.GetProbabilities(breakdown.Final, true);
        Assert.AreEqual($"성공 {61.2m:0.#}%   대성공 {5.1m:0.#}%   파괴 {6.5m:0.#}%", main);
        Assert.AreEqual($"성공 {61.2m:0.#}%   파괴 {6.5m:0.#}%", final);
        string row = EnhanceText.GetBreakdown(breakdown).Split('\n')[1];
        string[] cells = System.Text.RegularExpressions.Regex.Split(row, "<pos=[0-9]+%>");
        decimal[] expected = { 5.1m, 61.2m, 15.3m, 8.4m, 3.5m, 6.5m };
        Assert.AreEqual(7, cells.Length);
        for (int i = 0; i < expected.Length; i++)
        {
            Assert.AreEqual(expected[i], decimal.Parse(cells[i + 1]));
        }
    }
}
