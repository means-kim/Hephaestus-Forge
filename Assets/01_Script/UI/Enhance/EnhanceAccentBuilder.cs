using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 씬에 지정하지 않은 강화 강조 레이어를 처음 연결할 때 한 번만 만든다.
public static class EnhanceAccentBuilder
{
    // 콤보 표시 위에 겹쳐 반동과 파쇄를 보여 줄 글자
    public static TMP_Text CloneLabel(TMP_Text source)
    {
        TMP_Text label = Object.Instantiate(source, source.transform.parent, false);
        label.name = "ComboAccent";
        label.raycastTarget = false;
        label.text = "";
        return label;
    }

    // 기준 화면과 같은 자리의 바로 뒤에 둔다. 글자와 입력을 가리지 않는다.
    public static Image CreateBehind(RectTransform anchor, string name, Sprite sprite, Vector2 size)
    {
        var layer = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        layer.layer = anchor.gameObject.layer;
        var rect = (RectTransform)layer.transform;
        rect.SetParent(anchor.parent, false);
        rect.SetSiblingIndex(anchor.GetSiblingIndex());
        rect.anchorMin = anchor.anchorMin;
        rect.anchorMax = anchor.anchorMax;
        rect.anchoredPosition = anchor.anchoredPosition;
        rect.sizeDelta = size;
        var image = layer.GetComponent<Image>();
        image.sprite = sprite;
        image.raycastTarget = false;
        return image;
    }
}
