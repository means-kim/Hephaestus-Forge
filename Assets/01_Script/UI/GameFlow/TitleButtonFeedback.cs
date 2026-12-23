using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class TitleButtonFeedback : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
    IPointerDownHandler, IPointerUpHandler
{
    [SerializeField] private AudioSource _metal;
    [SerializeField] private AudioClip _hoverSound;
    [SerializeField] private AudioClip _wood;
    [SerializeField] private AudioClip _paper;

    private enum Surface { Metal, Wood, Paper }
    [SerializeField] private Surface _surface;
    private Vector3 _rest;
    private Button _button;
    private bool _hover;
    private bool _pressed;

    private void Awake()
    {
        _button = GetComponent<Button>();
        _rest = transform.localScale;
    }

    private bool CanReact => _button.isActiveAndEnabled && _button.IsInteractable();

    public void OnPointerEnter(PointerEventData data)
    {
        if (!CanReact)
        {
            return;
        }
        if (!_hover && _metal != null && _hoverSound != null)
        {
            _metal.PlayOneShot(_hoverSound);
        }
        _hover = true;
    }

    public void OnPointerExit(PointerEventData data)
    {
        _hover = false;
        _pressed = false;
    }

    public void OnPointerDown(PointerEventData data)
    {
        if (!CanReact)
        {
            return;
        }
        if (_pressed || data.button != PointerEventData.InputButton.Left)
        {
            return;
        }
        _pressed = true;
        // 한 프레임 안에 뗀 클릭도 눌림이 보이도록 즉시 반영한다.
        transform.localScale = _rest * 0.94f;
        if (_metal == null)
        {
            return;
        }
        var clip = _surface switch
        {
            Surface.Wood => _wood,
            Surface.Paper => _paper,
            _ => null
        };
        if (clip != null)
        {
            _metal.PlayOneShot(clip);
        }
        else
        {
            _metal.Play();
        }
    }

    public void OnPointerUp(PointerEventData data)
    {
        if (data.button == PointerEventData.InputButton.Left)
        {
            _pressed = false;
        }
    }

    private void Update()
    {
        if (!CanReact)
        {
            ResetFeedback();
            return;
        }
        float scale = _pressed ? 0.94f : _hover ? 1.05f : 1f;
        transform.localScale = Vector3.MoveTowards(transform.localScale, _rest * scale, Time.unscaledDeltaTime * 3f);
    }

    private void OnApplicationFocus(bool focused)
    {
        if (!focused)
        {
            ResetFeedback();
        }
    }

    private void OnDisable() => ResetFeedback();

    private void ResetFeedback()
    {
        _hover = false;
        _pressed = false;
        transform.localScale = _rest;
    }
}
