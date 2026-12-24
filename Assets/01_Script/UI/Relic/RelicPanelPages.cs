using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 관리창 아래쪽을 선택 유물 정보와 시너지 여섯 줄 중 하나로 바꾼다.
public class RelicPanelPages : MonoBehaviour
{
    [SerializeField] private GameObject _detail;
    [SerializeField] private GameObject _synergies;
    [SerializeField] private Button _toggle;
    [SerializeField] private TMP_Text _label;

    private void Awake() => _toggle.onClick.AddListener(Toggle);

    public void ShowDetail() => Show(false);

    private void Toggle() => Show(!_synergies.activeSelf);

    private void Show(bool synergies)
    {
        _detail.SetActive(!synergies);
        _synergies.SetActive(synergies);
        _label.text = synergies ? "유물 정보" : "시너지 목록";
    }
}
