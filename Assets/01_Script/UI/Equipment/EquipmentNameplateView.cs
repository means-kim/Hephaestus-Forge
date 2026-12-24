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

    // 일반 등급의 회색은 어두운 배경에서 읽기 어려워 글자만 밝게 쓴다.
    private static readonly Color CommonGray = new Color32(0x92, 0x92, 0x92, 0xFF);
    private static readonly Color ReadableGray = new Color32(0xDC, 0xDC, 0xDC, 0xFF);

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
        if (display == null)
        {
            gameObject.SetActive(false);
            _nameText.text = "";
            _levelText.text = "";
            _gradeText.text = "";
            _frame.sprite = null;
            return;
        }

        ColorUtility.TryParseHtmlString(display.GradeColorHex, out Color color);
        Color textColor = color == CommonGray ? ReadableGray : color;
        _nameText.text = display.Name;
        _nameText.color = textColor;
        _levelText.text = $"+{display.Level}";
        _gradeText.text = display.GradeName;
        _gradeText.color = textColor;
        _frame.sprite = _catalog.GetFrame(display.FrameAssetKey);
        _frame.color = color;
        // 이어하기로 다시 켜질 때도 이전 검의 이름과 테두리를 노출하지 않는다.
        gameObject.SetActive(true);
    }
}
