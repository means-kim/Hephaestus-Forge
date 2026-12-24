using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 눈 버튼으로 비밀번호를 보이거나 가린다. 가입 양식은 두 칸을 함께 바꾼다.
public class PasswordRevealView : MonoBehaviour
{
    [SerializeField] private TMP_InputField[] _inputs;
    [SerializeField] private Button _button;
    [SerializeField] private Image _icon;
    [SerializeField] private Sprite _showSprite;
    [SerializeField] private Sprite _hideSprite;

    private bool _isShown;

    public void Initialize()
    {
        _button.onClick.AddListener(() => Set(!_isShown));
    }

    public void Hide() => Set(false);

    private void Set(bool shown)
    {
        _isShown = shown;
        // 그림은 눌렀을 때 할 일을 나타낸다.
        _icon.sprite = shown ? _hideSprite : _showSprite;
        foreach (var input in _inputs)
        {
            input.contentType = shown ? TMP_InputField.ContentType.Standard : TMP_InputField.ContentType.Password;
            input.ForceLabelUpdate();
        }
    }
}
