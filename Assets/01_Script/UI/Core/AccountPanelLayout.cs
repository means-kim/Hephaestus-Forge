using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 계정 화면의 줄 높이를 고정하고 바탕을 깔아 뒤의 타이틀 그림이 글자와 섞이지 않게 한다.
public static class AccountPanelLayout
{
    private const float FormWidth = 696f;
    private const float FormRowHeight = 64f;
    private const int FormPadding = 28;
    // 화면 중앙에서 타이틀 로고 바로 아래까지의 거리
    private const float FormTop = 232f;
    private static readonly Color32 PanelColor = new(36, 17, 38, 240);

    // 로그인과 가입 폼은 위쪽을 고정해 안내가 길어지면 아래로만 늘어난다.
    public static void ApplyForm(Component view)
    {
        var form = (RectTransform)view.transform;
        form.pivot = new Vector2(0.5f, 1f);
        form.anchoredPosition = new Vector2(0f, FormTop);
        Apply(view, FormWidth, FormRowHeight, FormPadding);
    }

    public static void Apply(Component view, float width, float rowHeight, int padding)
    {
        var panel = (RectTransform)view.transform;
        panel.sizeDelta = new Vector2(width, panel.sizeDelta.y);
        var background = GetOrAdd<Image>(panel);
        background.color = PanelColor;
        background.raycastTarget = false;

        var group = GetOrAdd<VerticalLayoutGroup>(panel);
        group.padding = new RectOffset(padding, padding, padding, padding);
        group.spacing = 16f;
        group.childForceExpandHeight = false;
        GetOrAdd<ContentSizeFitter>(panel).verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        foreach (Transform row in panel)
        {
            // 글자는 최소 높이만 정해 두 줄까지는 다른 줄을 밀지 않고, 더 길면 바탕과 함께 늘어난다.
            GetOrAdd<LayoutElement>(row).minHeight = rowHeight;
            if (row.TryGetComponent(out TMP_InputField input))
            {
                input.textComponent.verticalAlignment = VerticalAlignmentOptions.Middle;
                ((TMP_Text)input.placeholder).verticalAlignment = VerticalAlignmentOptions.Middle;
            }
        }
    }

    private static T GetOrAdd<T>(Component target) where T : Component
    {
        return target.TryGetComponent(out T component) ? component : target.gameObject.AddComponent<T>();
    }
}
