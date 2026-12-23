using UnityEngine;

public class SynergyTriggerEffectView : MonoBehaviour
{
    [SerializeField] private SynergyBadgeView _badge;
    [SerializeField] private CanvasGroup _group;
    [SerializeField] private RectTransform _motion;

    private Vector2 _origin;
    private Vector3 _rest;
    private float _remaining;

    private void Awake()
    {
        _origin = _motion.anchoredPosition;
        _rest = _motion.localScale;
        _group.blocksRaycasts = false;
        ResetPose();
    }

    public void Play(SynergyVisualCatalog catalog, SynergyDto rule)
    {
        if (!isActiveAndEnabled)
        {
            return;
        }

        ResetPose();
        _badge.Show(catalog, rule, false, "발동!");
        _group.alpha = 1f;
        _remaining = 1f;
    }

    private void Update()
    {
        if (_remaining <= 0f)
        {
            return;
        }

        _remaining = Mathf.Max(0f, _remaining - Time.unscaledDeltaTime / 0.45f);
        float t = 1f - _remaining;
        _motion.anchoredPosition = _origin + Vector2.up * (48f * t);
        _motion.localScale = _rest * (1f + 0.2f * Mathf.Sin(t * Mathf.PI));
        _group.alpha = Mathf.Clamp01(_remaining * 3f);
        if (_remaining == 0f)
        {
            ResetPose();
        }
    }

    private void OnDisable() => ResetPose();

    private void ResetPose()
    {
        _remaining = 0;
        _group.alpha = 0;
        _motion.anchoredPosition = _origin;
        _motion.localScale = _rest;
    }
}
