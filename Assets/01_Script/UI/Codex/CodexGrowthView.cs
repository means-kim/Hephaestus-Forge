using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class CodexGrowthView : MonoBehaviour
{
    [SerializeField] private TMP_Text[] _labels;
    [SerializeField] private Image[] _gauges;

    public void Show(CodexGrowthRow[] rows)
    {
        for (int i = 0; i < rows.Length; i++)
        {
            var row = rows[i];
            string unit = row.Unit == "%p" ? "%" : row.Unit;
            _labels[i].text = $"{row.Label}  +{row.Bonus:0.##}/{row.Maximum:0.##}{row.Unit} ({row.Percent}%)\n"
                + $"{row.Timing}  {row.Result:0.##}{unit}";
            _gauges[i].fillAmount = (float)row.Ratio;
        }
    }
}
