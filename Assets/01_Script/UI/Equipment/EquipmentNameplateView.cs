using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 활성 장비의 이름, 강화 단계와 등급을 표시한다.
public class EquipmentNameplateView : MonoBehaviour
{
    [SerializeField] private EquipmentVisualCatalog _catalog;
    [SerializeField] private TMP_Text _nameText;
    [SerializeField] private TMP_Text _levelText;
    [SerializeField] private TMP_Text _gradeText;
    [SerializeField] private Image _frame;

    private GetActiveEquipmentDisplayUseCase _getActiveEquipmentDisplayUseCase;

    public void Initialize(GetActiveEquipmentDisplayUseCase getActiveEquipmentDisplayUseCase)
    {
        Unsubscribe();
        _getActiveEquipmentDisplayUseCase = getActiveEquipmentDisplayUseCase;
        _getActiveEquipmentDisplayUseCase.Changed += Show;
        Show(_getActiveEquipmentDisplayUseCase.Execute());
    }

    private void OnDestroy() => Unsubscribe();

    private void Unsubscribe()
    {
        if (_getActiveEquipmentDisplayUseCase != null)
        {
            _getActiveEquipmentDisplayUseCase.Changed -= Show;
        }
    }

    private void Show(EquipmentDisplay display)
    {
        gameObject.SetActive(display != null);
        if (display == null)
        {
            return;
        }

        ColorUtility.TryParseHtmlString(display.GradeColorHex, out Color color);
        _nameText.text = display.Name;
        _nameText.color = color;
        _levelText.text = $"+{display.Level}";
        _gradeText.text = display.GradeName;
        _gradeText.color = color;
        _frame.sprite = _catalog.GetFrame(display.FrameAssetKey);
        _frame.color = color;
    }
}
