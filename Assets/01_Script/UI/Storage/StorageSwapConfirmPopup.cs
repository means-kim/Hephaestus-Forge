using System;
using System.Linq;
using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class StorageSwapConfirmPopup : MonoBehaviour
{
    [SerializeField] private TMP_Text _description;
    [SerializeField] private Image _active;
    [SerializeField] private Image _target;
    [SerializeField] private Button _accept;
    [SerializeField] private Button _cancel;

    private UniTaskCompletionSource<bool> _choice;

    public void Initialize()
    {
        _accept.onClick.AddListener(() => _choice?.TrySetResult(true));
        StoragePressGuard.Bind(_accept);
        _cancel.onClick.AddListener(Cancel);
    }

    public void Cancel() => _choice?.TrySetResult(false);

    public async UniTask<bool> ConfirmAsync(StorageViewModel view, int index, int combo, Func<string, Sprite> sprite)
    {
        if (_choice != null)
        {
            return false;
        }
        EquipmentDisplay item = view.Items[index];
        _active.sprite = sprite(view.Active.AssetKey);
        _target.sprite = sprite(item.AssetKey);
        _description.text = $"{Label(view.Active)} ↔ {Label(item)}\n교체하시겠습니까?";
        if (combo > 0)
        {
            _description.text += $"\n{combo} 콤보가 초기화됩니다.";
        }

        if (view.LostEffects.Count > 0)
        {
            _description.text += "\n교체하면 사라지는 효과\n" + string.Join(", ",
                view.LostEffects.Select(id => id == "B04" ? "모이라이의 섭리" : "프로메테우스의 신화"));
        }

        _choice = new UniTaskCompletionSource<bool>();
        gameObject.SetActive(true);
        try
        {
            return isActiveAndEnabled && await _choice.Task;
        }
        finally
        {
            _choice = null;
            gameObject.SetActive(false);
        }
    }

    private static string Label(EquipmentDisplay item) => $"+{item.Level} {item.Name} ({item.GradeName})";

    private void OnDisable() => Cancel();
}
