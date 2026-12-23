using System;
using UnityEngine;
using UnityEngine.UI;

// 화면별로 지정한 이미지만 교체한다. 비활성 팝업의 이미지도 직접 참조할 수 있다.
public class CommonUiStyleView : MonoBehaviour
{
    [Serializable]
    private class Binding
    {
        public Image Target;
        public CommonUiArt Art;
    }

    [SerializeField] private CommonUiCatalog _catalog;
    [SerializeField] private Binding[] _bindings = Array.Empty<Binding>();

    private void Awake()
    {
        Apply();
    }

    [ContextMenu("Apply Common UI")]
    public void Apply()
    {
        if (_catalog == null)
        {
            return;
        }

        foreach (var binding in _bindings)
        {
            if (binding != null)
            {
                _catalog.Apply(binding.Target, binding.Art);
            }
        }
    }
}
