using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class CodexGrowthView : MonoBehaviour
{
    [SerializeField] private TMP_Text[] _labels;
    [SerializeField] private Image[] _gauges;

    // 완성 연출도 성장 현황과 같은 게이지 그림을 쓴다.
    internal Sprite GaugeSprite
    {
        get
        {
            var gauge = _gauges?.FirstOrDefault();
            return gauge != null ? gauge.sprite : null;
        }
    }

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
