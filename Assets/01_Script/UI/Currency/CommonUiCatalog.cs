using System;
using UnityEngine;
using UnityEngine.UI;

[CreateAssetMenu(menuName = "Hephaestus Forge/Common UI Catalog")]
public class CommonUiCatalog : ScriptableObject
{
    [Serializable]
    private class Entry
    {
        public CommonUiArt Key;
        public Sprite Sprite;
    }

    [SerializeField] private Entry[] _entries = Array.Empty<Entry>();

    public Sprite Get(CommonUiArt key)
    {
        return Array.Find(_entries, entry => entry.Key == key)?.Sprite;
    }

    public void Apply(Image image, CommonUiArt key)
    {
        Sprite sprite = Get(key);
        if (image == null || sprite == null)
        {
            return;
        }

        image.sprite = sprite;
        image.color = Color.white;
        // 게이지 진행도, 버튼의 대상과 입력 설정은 원래 컴포넌트가 맡는다.
        if (image.type != Image.Type.Filled)
        {
            bool sliced = sprite.border != Vector4.zero;
            image.type = sliced ? Image.Type.Sliced : Image.Type.Simple;
            image.preserveAspect = !sliced;
        }
    }
}
