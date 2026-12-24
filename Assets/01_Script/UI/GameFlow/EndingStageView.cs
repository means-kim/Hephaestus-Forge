using UnityEngine;
using UnityEngine.UI;

// 독백 동안 모루 위의 검을 천천히 띄우고 불티를 반짝인다. 시간은 EndingView가 넘겨 숨김 중에는 함께 멈춘다.
public class EndingStageView : MonoBehaviour
{
    private const float FloatHeight = 8;

    [SerializeField] private RectTransform _sword;
    [SerializeField] private Image[] _motes;

    public void Draw(float t)
    {
        _sword.anchoredPosition = Vector2.up * (FloatHeight * Mathf.Sin(t * 1.6f));
        for (int i = 0; i < _motes.Length; i++)
        {
            _motes[i].canvasRenderer.SetAlpha(0.6f + (0.4f * Mathf.Sin((t * 2) + (i * 1.7f))));
        }
    }
}
