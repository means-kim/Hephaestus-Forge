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
        Assert.AreEqual($"성공 {61.2m:0.#}% 대성공 {5.1m:0.#}% 실패 {15.3m:0.#}%\n" +
            $"미끄러짐 {8.4m:0.#}% 대실패 {3.5m:0.#}% 파괴 {6.5m:0.#}%",
            System.Text.RegularExpressions.Regex.Replace(main, "<pos=[0-9]+%>", " "));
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

    // CUR-TC-45. 실제로 돌려받은 금액만 보이고 무료 강화에서는 생략한다.
    [TestCase("great_success", 300, "대성공 +4\n<size=60%>300 G 반환</size>")]
    [TestCase("great_success", 0, "대성공 +4")]
    [TestCase("success", 0, "성공 +4")]
    public void GreatSuccessShowsRefundedGold(string type, long refund, string expected)
    {
        var result = new EnhanceResultDto
        {
            InitialResult = type,
            FinalResult = type,
            AppliedDelta = 4,
            RefundGold = refund,
            Evolution = new EnhanceEvolutionDto { FirstReachedIndices = new int[0] },
            Special = new EnhanceSpecialDto { Boundaries = new int[0] }
        };
        var plan = new EnhancePresentationPlan(
            result, new EquipmentEvolutionDiff(EquipmentTestData.CreateResolver(), 10, 14), 0);
        Assert.AreEqual(expected, EnhanceText.GetResult(plan));
    }
}
