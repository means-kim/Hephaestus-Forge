using TMPro;
using UnityEngine;

// 결과 화면에 이번 회차와 전체 누적 재화 통계를 표시한다. 결과 화면이 Show를 부른다.
public class CurrencyResultStatsView : MonoBehaviour
{
    [SerializeField] private TMP_Text _runText;
    [SerializeField] private TMP_Text _lifetimeText;

    private GetRunCurrencyStatisticsUseCase _getRunCurrencyStatisticsUseCase;

    public void Initialize(GetRunCurrencyStatisticsUseCase getRunCurrencyStatisticsUseCase)
    {
        _getRunCurrencyStatisticsUseCase = getRunCurrencyStatisticsUseCase;
    }

    public void Show()
    {
        (CurrencyStatistics run, CurrencyStatistics lifetime) = _getRunCurrencyStatisticsUseCase.Execute();
        _runText.text = Format(run);
        _lifetimeText.text = Format(lifetime);
        gameObject.SetActive(true);
    }

    // 줄 순서는 씬의 항목 이름과 같다: 골드 획득, 골드 소비, 에테르 획득, 에테르 소비
    private static string Format(CurrencyStatistics statistics)
    {
        return string.Join(
            "\n",
            GoldFormatter.Format(statistics.GoldEarned),
            GoldFormatter.Format(statistics.GoldSpent),
            EtherFormatter.Format(statistics.EtherEarned),
            EtherFormatter.Format(statistics.EtherSpent));
    }
}
