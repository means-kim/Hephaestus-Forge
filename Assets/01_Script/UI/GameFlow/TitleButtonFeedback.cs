using UnityEngine;
using UnityEngine.EventSystems;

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
    private bool _hover;
    private bool _pressed;

    private void Awake()
    {
        _rest = transform.localScale;
    }

    public void OnPointerEnter(PointerEventData data)
    {
        if (!_hover && _metal != null && _hoverSound != null)
        {
            _metal.PlayOneShot(_hoverSound);
        }
        _hover = true;
    }

    public void OnPointerExit(PointerEventData data)
    {
        _hover = false;
    }

    public void OnPointerDown(PointerEventData data)
    {
        if (_pressed || data.button != PointerEventData.InputButton.Left)
        {
            return;
        }
        _pressed = true;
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
        float scale = _pressed ? 0.94f : _hover ? 1.05f : 1f;
        transform.localScale = Vector3.MoveTowards(transform.localScale, _rest * scale, Time.unscaledDeltaTime * 3f);
    }

    private void OnDisable()
    {
        _hover = false;
        _pressed = false;
        transform.localScale = _rest;
    }
}
