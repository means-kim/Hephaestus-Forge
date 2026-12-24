using UnityEngine.UI;

// 저장 안내의 기본 선택은 색조 변화만으로 구별하기 어려워 소리 스위치와 같은 테두리를 쓴다.
internal static class SaveButtonFocus
{
    public static void Attach(Button button)
    {
        if (button.targetGraphic == null || button.TryGetComponent<AudioToggleFocus>(out _))
        {
            return;
        }
        button.gameObject.AddComponent<AudioToggleFocus>().Connect(button.targetGraphic);
    }
}
