using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 수집 항목과 보관, 철회 방법을 보여 준다.
public class AnalyticsDetailView : MonoBehaviour
{
    [SerializeField] private TMP_Text _titleText;
    [SerializeField] private TMP_Text _bodyText;
    [SerializeField] private Button _closeButton;

    public void Initialize(UnityEngine.Events.UnityAction onClose)
    {
        _titleText.text = AnalyticsText.DetailTitle;
        _bodyText.text = AnalyticsText.Detail;
        _closeButton.navigation = new Navigation { mode = Navigation.Mode.None };
        _closeButton.onClick.AddListener(onClose);
    }

    public Button Show()
    {
        gameObject.SetActive(true);
        return _closeButton;
    }

    public void Hide()
    {
        gameObject.SetActive(false);
    }
}
