using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// Tab과 방향키를 양식 안의 순서로만 옮긴다. 자동 이동은 창 뒤의 대장간 버튼까지 고를 수 있어 쓰지 않는다.
public class FormKeyNavigation : MonoBehaviour
{
    [SerializeField] private Selectable[] _order;

    private void Awake()
    {
        for (int i = 0; i < _order.Length; i++)
        {
            var previous = i > 0 ? _order[i - 1] : null;
            var next = i < _order.Length - 1 ? _order[i + 1] : null;
            // 입력란의 좌우 키는 글자 사이를 옮기는 데 쓴다.
            bool isInput = _order[i] is TMP_InputField;
            _order[i].navigation = new Navigation
            {
                mode = Navigation.Mode.Explicit,
                selectOnUp = previous,
                selectOnDown = next,
                selectOnLeft = isInput ? null : previous,
                selectOnRight = isInput ? null : next
            };
        }
    }

    private void Update()
    {
        var keyboard = Keyboard.current;
        if (keyboard != null && keyboard.tabKey.wasPressedThisFrame)
        {
            Move(keyboard.shiftKey.isPressed ? -1 : 1);
        }
    }

    private void Move(int step)
    {
        var system = EventSystem.current;
        if (system == null)
        {
            return;
        }

        var next = GetNext(system.currentSelectedGameObject, step);
        if (next.IsInteractable())
        {
            next.Select();
        }
    }

    // 양식 밖에서 누르면 첫 칸부터 시작하고 양쪽 끝은 이어진다.
    public Selectable GetNext(GameObject current, int step)
    {
        int index = Array.FindIndex(_order, item => item.gameObject == current);
        return index < 0 ? _order[0] : _order[(index + step + _order.Length) % _order.Length];
    }

    public static bool SelectEmpty(params TMP_InputField[] inputs)
    {
        var empty = Array.Find(inputs, input => string.IsNullOrEmpty(input.text));
        if (empty == null)
        {
            return false;
        }

        empty.Select();
        // 방금 Enter로 입력이 끝난 칸이면 선택은 그대로이므로 다시 연다.
        empty.ActivateInputField();
        return true;
    }
}
