using TMPro;
using UnityEngine;

public class EndingCreditsView : MonoBehaviour
{
    [SerializeField] private RectTransform _viewport;
    [SerializeField] private TMP_Text _body;
    [SerializeField] private string _developer;
    [SerializeField, TextArea] private string _additionalCredits;
    private float _distance;
    private Vector2 _size;

    public void Begin(EndingSequence sequence)
    {
        _body.color = Color.white;
        _body.alignment = TextAlignmentOptions.Center;
        _body.richText = true;
        _body.text = EndingCreditText.Compose(_developer, _additionalCredits);
        Canvas.ForceUpdateCanvases();
        Measure(sequence);
        Draw(sequence);
    }

    public void Draw(EndingSequence sequence)
    {
        if (_viewport.rect.size != _size)
        {
            Measure(sequence);
        }
        _body.rectTransform.anchoredPosition = Vector2.up * Mathf.Lerp(0, _distance, sequence.Age / sequence.CreditSeconds);
    }

    private void Measure(EndingSequence sequence)
    {
        _size = _viewport.rect.size;
        float height = _body.GetPreferredValues(_body.text, Mathf.Max(1, _size.x), Mathf.Infinity).y;
        RectTransform rect = _body.rectTransform;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0);
        rect.pivot = new Vector2(0.5f, 1);
        rect.sizeDelta = new Vector2(_size.x, height);
        _distance = height + _size.y;
        sequence.MeasureCredits(height, _size.y);
    }
}
