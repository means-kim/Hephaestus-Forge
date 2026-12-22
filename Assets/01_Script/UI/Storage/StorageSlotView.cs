using System;
using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class StorageSlotView : MonoBehaviour
{
    [SerializeField] private Button _button;
    [SerializeField] private Image _icon;
    [SerializeField] private Image _frame;
    [SerializeField] private TMP_Text _label;
    [SerializeField] private GameObject _highlight;

    public void Initialize(int index, Action<int> click)
    {
        _button.onClick.AddListener(() => click(index));
    }

    public void Render(int index, EquipmentDisplay item, bool selected, Func<string, Sprite> sprite)
    {
        _icon.sprite = item == null ? null : sprite(item.AssetKey);
        _icon.enabled = _icon.sprite != null;
        _label.text = item == null ? $"{index + 1}  빈칸" : $"{index + 1}  +{item.Level} {item.Name}";
        _frame.color = item != null && ColorUtility.TryParseHtmlString(item.GradeColorHex, out Color color)
            ? color : Color.white;
        _highlight.SetActive(selected);
    }

    public async UniTask PlayAsync(float duration)
    {
        Vector3 scale = transform.localScale;
        try
        {
            for (float time = 0; time < duration; time += Time.unscaledDeltaTime)
            {
                transform.localScale = scale * (1f + 0.12f * Mathf.Sin(Mathf.PI * time / duration));
                await UniTask.Yield(destroyCancellationToken);
            }
        }
        finally
        {
            if (this != null)
            {
                transform.localScale = scale;
            }
        }
    }
}
