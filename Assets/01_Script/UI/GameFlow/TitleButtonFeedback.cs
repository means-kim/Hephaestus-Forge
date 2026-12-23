using UnityEngine;
using UnityEngine.EventSystems;

public class TitleButtonFeedback : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
    IPointerDownHandler, IPointerUpHandler
{
    [SerializeField] private AudioSource _metal;
    [SerializeField] private AudioClip _hoverSound;
    [SerializeField] private AudioClip _wood;
    [SerializeField] private AudioClip _paper;

    private Vector3 _rest;
    private bool _hover;
    private bool _pressed;

    private void Awake()
    {
        _rest = transform.localScale;
    }

    public void OnPointerEnter(PointerEventData data)
    {
        _hover = true;
    }

    public void OnPointerExit(PointerEventData data)
    {
        _hover = false;
    }

    public void OnPointerDown(PointerEventData data)
    {
        _pressed = data.button == PointerEventData.InputButton.Left;
        if (_pressed)
        {
            if (_metal != null)
            {
                _metal.Play();
            }
        }
    }

    public void OnPointerUp(PointerEventData data)
    {
        _pressed = false;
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
