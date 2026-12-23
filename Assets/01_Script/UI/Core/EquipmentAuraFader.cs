using UnityEngine;

// CanvasGroup의 투명도에 맞춰 장비 주변의 오라와 입자를 줄인다. 오라는 Canvas 밖에 있어 직접 흐려지지 않는다.
[RequireComponent(typeof(CanvasGroup))]
public class EquipmentAuraFader : MonoBehaviour
{
    [SerializeField] private Transform _effectRoot;

    private CanvasGroup _group;

    private void Awake()
    {
        _group = GetComponent<CanvasGroup>();
    }

    private void LateUpdate()
    {
        _effectRoot.localScale = Vector3.one * _group.alpha;
    }
}
