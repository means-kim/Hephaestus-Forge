using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 수집 항목과 보관, 철회 방법을 보여 준다.
public class AnalyticsDetailView : MonoBehaviour
{
    [SerializeField] private TMP_Text _titleText;
    [SerializeField] private TMP_Text _bodyText;
    [SerializeField] private Button _closeButton;

    public void Initialize()
    {
        _titleText.text = AnalyticsText.DetailTitle;
        _bodyText.text = AnalyticsText.Detail;
        _closeButton.onClick.AddListener(Hide);
    }

    public void Show()
    {
        gameObject.SetActive(true);
    }

    public void Hide()
    {
        gameObject.SetActive(false);
    }
}
