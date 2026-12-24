using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 비활성 버튼은 어둡게 비치므로 짙은 글자 대신 밝은 글자로 바꾼다.
internal static class ShopButtonLabel
{
    private static readonly Color Enabled = new(0.149f, 0.0667f, 0.1647f);

    internal static void SetInteractable(Button button, bool interactable)
    {
        button.interactable = interactable;
        foreach (var label in button.GetComponentsInChildren<TMP_Text>(true))
        {
            label.color = interactable ? Enabled : Color.white;
        }
    }
}
