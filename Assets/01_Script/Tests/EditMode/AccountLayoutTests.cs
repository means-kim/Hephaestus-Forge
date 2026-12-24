using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// 1280×720과 1920×1080은 비율이 같아 캔버스의 논리 크기가 모두 1920×1080이다.
public class AccountLayoutTests
{
    private const string LongMessage = "서버에 연결하지 못했습니다. 인터넷 연결을 확인한 뒤 잠시 후 다시 시도해 주세요. "
        + "문제가 계속되면 게임을 다시 실행하고 같은 아이디로 로그인해 주세요. 저장된 진행 상황은 유지됩니다.";

    private Scene _scene;
    private GameObject _canvas;

    [SetUp]
    public void SetUp()
    {
        _scene = EditorSceneManager.OpenPreviewScene("Assets/00_Scenes/GameScene.unity");
        _canvas = new GameObject("Canvas", typeof(Canvas));
        _canvas.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
        ((RectTransform)_canvas.transform).sizeDelta = new Vector2(1920f, 1080f);
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(_canvas);
        EditorSceneManager.ClosePreviewScene(_scene);
    }

    [TestCase(false)]
    [TestCase(true)]
    public void 오류_문구가_길어도_폼이_겹치거나_화면을_벗어나지_않는다(bool isSignUp)
    {
        var form = isSignUp ? CreateSignUp() : CreateSignIn();
        var message = form.Find("MessageText").GetComponent<TMP_Text>();
        float[] empty = Rebuild(form, message, string.Empty);
        float[] twoLines = Rebuild(form, message, "첫째 줄\n둘째 줄");
        Assert.That(twoLines, Is.EqualTo(empty).Within(0.1f), "안내가 떠도 입력란과 버튼은 움직이지 않는다.");
        CheckRows(form);

        Rebuild(form, message, LongMessage);
        CheckRows(form);
        Assert.That(message.preferredHeight, Is.LessThanOrEqualTo(message.rectTransform.rect.height + 0.1f));
        foreach (var input in form.GetComponentsInChildren<TMP_InputField>(true))
        {
            Assert.That(input.textComponent.verticalAlignment, Is.EqualTo(VerticalAlignmentOptions.Middle));
            Assert.That(((TMP_Text)input.placeholder).verticalAlignment, Is.EqualTo(VerticalAlignmentOptions.Middle));
        }
    }

    [Test]
    public void 계정_패널은_가장_긴_아이디도_바탕_안에_한_줄로_보여_준다()
    {
        var view = Copy<AccountView>();
        view.Initialize(null);
        var panel = (RectTransform)view.transform;
        var id = panel.Find("LoginIdText").GetComponent<TMP_Text>();
        Rebuild(panel, id, new string('W', 16));
        CheckRows(panel);
        Assert.That(id.GetPreferredValues(id.text).x, Is.LessThanOrEqualTo(id.rectTransform.rect.width));
        Assert.That(panel.GetComponent<Image>().raycastTarget, Is.False);
    }

    private RectTransform CreateSignIn()
    {
        var view = Copy<SignInView>();
        view.Initialize(null);
        return (RectTransform)view.transform;
    }

    private RectTransform CreateSignUp()
    {
        var view = Copy<SignUpView>();
        view.Initialize(null);
        return (RectTransform)view.transform;
    }

    private T Copy<T>() where T : Component
    {
        var source = _scene.GetRootGameObjects().Select(root => root.GetComponentInChildren<T>(true)).First(view => view != null);
        var copy = Object.Instantiate(source, _canvas.transform);
        copy.gameObject.SetActive(true);
        return copy;
    }

    // 안내 줄을 뺀 나머지 줄의 위치를 돌려준다.
    private static float[] Rebuild(RectTransform panel, TMP_Text text, string value)
    {
        text.text = value;
        LayoutRebuilder.ForceRebuildLayoutImmediate(panel);
        return GetRows(panel).Where(row => row != text.transform).Select(row => GetBounds(row).yMax).ToArray();
    }

    private static IEnumerable<RectTransform> GetRows(RectTransform panel)
    {
        return panel.Cast<RectTransform>();
    }

    private void CheckRows(RectTransform panel)
    {
        var bounds = GetBounds(panel);
        var screen = GetBounds((RectTransform)_canvas.transform);
        Assert.That(bounds.yMin, Is.GreaterThanOrEqualTo(screen.yMin));
        Assert.That(bounds.yMax, Is.LessThanOrEqualTo(screen.yMax));
        float bottom = bounds.yMax;
        // AccountView처럼 순서가 바뀐 배치도 위에서 아래로 비교한다.
        foreach (var row in GetRows(panel).OrderByDescending(row => GetBounds(row).yMax))
        {
            var rect = GetBounds(row);
            Assert.That(rect.yMax, Is.LessThanOrEqualTo(bottom + 0.1f), row.name);
            Assert.That(rect.xMin, Is.GreaterThanOrEqualTo(bounds.xMin), row.name);
            Assert.That(rect.xMax, Is.LessThanOrEqualTo(bounds.xMax), row.name);
            bottom = rect.yMin;
        }
        Assert.That(bottom, Is.GreaterThanOrEqualTo(bounds.yMin - 0.1f));
    }

    private static Rect GetBounds(RectTransform target)
    {
        var corners = new Vector3[4];
        target.GetWorldCorners(corners);
        return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
    }
}
