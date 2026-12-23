using UnityEngine;
using UnityEngine.UI;

// 높은 콤보가 0이 되면 콤보 글자에서 금속 조각을 흩뿌린다.
public sealed class ComboBreakLayer
{
    private const int BaseCount = 8;
    private const int MaxCount = 14;
    private const float Reach = 110;
    private const float Fall = 90;

    private Image[] _pieces;

    // 20콤보(4단계)부터 조각을 내고 구간이 높을수록 늘린다.
    public static int GetCount(EnhancePresentationPlan plan)
    {
        return plan.BreakCombo && plan.PreviousTier >= 4 ? Mathf.Min(MaxCount, BaseCount + ((plan.PreviousTier - 4) * 3)) : 0;
    }

    public void Draw(RectTransform anchor, Sprite sprite, int count, Color color, float progress)
    {
        if (count == 0 || sprite == null)
        {
            Hide();
            return;
        }

        _pieces ??= new Image[MaxCount];
        for (int i = 0; i < count; i++)
        {
            if (_pieces[i] == null)
            {
                _pieces[i] = EnhanceAccentBuilder.CreateBehind(anchor, "ComboPiece", sprite, Vector2.one * 16);
            }

            float angle = 2 * Mathf.PI * (i + 0.5f) / count;
            var offset = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle) * 0.5f) * (Reach * Mathf.Sqrt(progress));
            _pieces[i].rectTransform.anchoredPosition = anchor.anchoredPosition + offset + (Vector2.down * (Fall * progress * progress));
            _pieces[i].rectTransform.localRotation = Quaternion.Euler(0, 0, progress * (i % 2 == 0 ? 360 : -360));
            color.a = 1 - progress;
            _pieces[i].color = color;
            _pieces[i].enabled = progress < 1;
        }
    }

    public void Hide()
    {
        foreach (Image piece in _pieces ?? System.Array.Empty<Image>())
        {
            if (piece != null)
            {
                piece.enabled = false;
            }
        }
    }
}
