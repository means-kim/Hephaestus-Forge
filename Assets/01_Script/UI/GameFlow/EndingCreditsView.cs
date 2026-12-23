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
        _body.text = Heading("Hephaestus Forge") + Heading("1인 개발") + _developer +
            Heading("아트 · 사운드 제작 도구") + "Astra 6.3 Extra High" +
            Heading("게임 엔진") + "Unity 6000.3.22f1" +
            Heading("라이브러리") + "UniTask · DOTween · Supabase" +
            Heading("사용 폰트") + "갈무리11\nCopyright © 2019–2025 Lee Minseo\nSIL Open Font License 1.1" +
            Heading("개발 지원") + "Claude · Codex" +
            "\n\n" + _additionalCredits + Heading("플레이해 주셔서 감사합니다.");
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

    private static string Heading(string text) => $"\n\n<color=#FFD575>{text}</color>\n";
}
