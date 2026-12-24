using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// 최종 강화 버튼의 호버·누름 반응. 홀드 진행과 완료 판정은 HoldButtonView가 맡는다.
public class HoldButtonFeedback : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    private const float HoverScale = 1.05f;
    private const float HoldScale = 0.94f;
    private const float ScalePerSecond = 3;

    private static readonly Color HoldColor = new(0.8f, 0.8f, 0.8f, 1);

    [SerializeField] private HoldButtonView _hold;
    [SerializeField] private Image _image;
    [SerializeField] private AudioSource _press;
    [SerializeField] private AudioClip _hoverSound;

    private bool _hover;
    private float _scale = 1;

    private bool Highlighted => _hover || _hold.IsSelected;

    private void OnEnable() => _hold.HoldStarted += Press;

    private void OnDisable()
    {
        _hold.HoldStarted -= Press;
        _hover = false;
        Apply(1, Color.white);
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (!_hover && _hold.CanStart)
        {
            _press.PlayOneShot(_hoverSound);
        }
        _hover = true;
    }

    public void OnPointerExit(PointerEventData eventData) => _hover = false;

    private void Press()
    {
        _press.Play();
        // 짧게 눌렀다 떼도 눌림이 보이도록 바로 반영한다.
        Apply(HoldScale, HoldColor);
    }

    private void Update() => Advance(Time.unscaledDeltaTime);

    private void Advance(float delta)
    {
        float target = _hold.IsHolding ? HoldScale : 1;
        if (!_hold.IsHolding && _hold.CanStart)
        {
            target = Highlighted ? HoverScale : 1;
        }
        Apply(Mathf.MoveTowards(_scale, target, delta * ScalePerSecond), _hold.IsHolding ? HoldColor : Color.white);
    }

    private void Apply(float scale, Color color)
    {
        _scale = scale;
        transform.localScale = new Vector3(scale, scale, 1);
        _image.color = color;
        // 버튼이 작아질 때 가장자리의 포인터가 벗어나 홀드가 끊기지 않게 누르는 영역은 그대로 둔다.
        Vector2 padding = _image.rectTransform.rect.size * ((1 - (1 / scale)) / 2);
        _image.raycastPadding = new Vector4(padding.x, padding.y, padding.x, padding.y);
    }
}
