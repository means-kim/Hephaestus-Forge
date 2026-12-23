using System;
using UnityEngine;
using UnityEngine.UI;

// 모루 위의 장비를 끌 때 따라다닐 그림을 활성 장비에 맞춘다. 회차 밖에서는 끌 수 없다.
public class EquipmentDragView : MonoBehaviour
{
    [SerializeField] private Image _image;

    private GetActiveEquipmentDisplayUseCase _getActiveEquipmentDisplayUseCase;
    private Func<string, Sprite> _getSprite;

    public void Initialize(
        GetActiveEquipmentDisplayUseCase getActiveEquipmentDisplayUseCase, Func<string, Sprite> getSprite)
    {
        _getActiveEquipmentDisplayUseCase = getActiveEquipmentDisplayUseCase;
        _getSprite = getSprite;
        _getActiveEquipmentDisplayUseCase.Changed += Show;
        gameObject.SetActive(false);
    }

    private void OnDestroy()
    {
        if (_getActiveEquipmentDisplayUseCase != null)
        {
            _getActiveEquipmentDisplayUseCase.Changed -= Show;
        }
    }

    private void Show(EquipmentDisplay display)
    {
        gameObject.SetActive(display != null);
        if (display != null)
        {
            _image.sprite = _getSprite(display.AssetKey);
        }
    }
}
