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

    public bool HasViewport => _viewport.rect.width > 0 && _viewport.rect.height > 0;

    public void Begin(EndingSequence sequence)
    {
        _body.color = Color.white;
        _body.alignment = TextAlignmentOptions.Center;
        _body.richText = true;
        _body.text = EndingCreditText.Compose(_developer, _additionalCredits);
        Canvas.ForceUpdateCanvases();
        _size = Vector2.zero;
        Prepare(sequence);
    }

    public void Prepare(EndingSequence sequence)
    {
        if (!HasViewport)
        {
            return;
        }
        if (_viewport.rect.size != _size)
        {
            Measure(sequence);
        }
    }

    public void Draw(float progress) =>
        _body.rectTransform.anchoredPosition = Vector2.up * Mathf.Lerp(0, _distance, progress);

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
