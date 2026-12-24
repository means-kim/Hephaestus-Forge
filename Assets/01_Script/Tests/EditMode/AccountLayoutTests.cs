using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// 1280×720과 1920×1080은 비율이 같아 캔버스의 논리 크기가 모두 1920×1080이다. 2560×1080은 약 2217×935이다.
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
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(_canvas);
        EditorSceneManager.ClosePreviewScene(_scene);
    }

    [TestCase(false, 1920f, 1080f)]
    [TestCase(true, 1920f, 1080f)]
    [TestCase(false, 2217f, 935f)]
    [TestCase(true, 2217f, 935f)]
    public void 오류_문구가_길어도_폼이_겹치거나_화면을_벗어나지_않는다(bool isSignUp, float width, float height)
    {
        Resize(width, height);
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/02_Prefab/Core/Login.prefab");
        var popup = Object.Instantiate(prefab, _canvas.transform);
        popup.SetActive(true);
        var frame = (RectTransform)popup.transform.Find("Frame");
        var form = (RectTransform)frame.Find(isSignUp ? "SignUpView" : "SignInView");
        frame.Find("SignInView").gameObject.SetActive(!isSignUp);
        form.gameObject.SetActive(true);
        CheckInside(frame, (RectTransform)_canvas.transform);

        var message = form.Find("MessageText").GetComponent<TMP_Text>();
        message.text = LongMessage;
        message.ForceMeshUpdate(true, true);
        Assert.That(message.isTextOverflowing, Is.False);
        Assert.That(message.textBounds.size.y, Is.LessThanOrEqualTo(message.rectTransform.rect.height));
        CheckChildren(form, frame);
        foreach (var header in new[] { "TitlePlate", "Close" })
        {
            var rect = GetBounds((RectTransform)frame.Find(header));
            Assert.That(form.Cast<RectTransform>().Any(row => GetBounds(row).Overlaps(rect)), Is.False, header);
        }
        foreach (var input in form.GetComponentsInChildren<TMP_InputField>(true))
        {
            Assert.That(input.textComponent.verticalAlignment, Is.EqualTo(VerticalAlignmentOptions.Middle));
            Assert.That(((TMP_Text)input.placeholder).verticalAlignment, Is.EqualTo(VerticalAlignmentOptions.Middle));
        }
    }

    // 눈 버튼은 비밀번호 칸 안에 있지만 입력한 글자를 가리지 않는다.
    [TestCase("SignInView")]
    [TestCase("SignUpView")]
    public void 비밀번호_보기_버튼은_글자_영역_밖에_있다(string form)
    {
        Resize(1920f, 1080f);
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/02_Prefab/Core/Login.prefab");
        var root = Object.Instantiate(prefab, _canvas.transform).transform.Find("Frame/" + form);
        var reveal = GetBounds((RectTransform)root.Find("Reveal"));
        Assert.That(GetBounds((RectTransform)root.Find("PasswordInput")).Contains(reveal.center), Is.True);
        Assert.That(GetBounds((RectTransform)root.Find("PasswordInput/Text Area")).Overlaps(reveal), Is.False);
    }

    [Test]
    public void 계정_패널은_가장_긴_아이디도_바탕_안에_한_줄로_보여_준다()
    {
        Resize(1920f, 1080f);
        var panel = CopyPanel();
        var id = panel.Find("LoginIdText").GetComponent<TMP_Text>();
        id.text = new string('W', 16);
        id.ForceMeshUpdate(true, true);
        Assert.That(id.textInfo.lineCount, Is.EqualTo(1));
        Assert.That(id.textBounds.size.x, Is.LessThanOrEqualTo(id.rectTransform.rect.width));
        CheckChildren(panel, panel);
        Assert.That(panel.GetComponent<Image>().raycastTarget, Is.False);
    }

    // 2560×1080에서 초기화 버튼이 화면 아래로 나간 적이 있다.
    [TestCase(1920f, 1080f)]
    [TestCase(2217f, 935f)]
    public void 계정_패널과_초기화_버튼은_넓은_화면에서도_화면_안에_있다(float width, float height)
    {
        Resize(width, height);
        var screen = (RectTransform)_canvas.transform;
        var panel = CopyPanel();
        var reset = Object.Instantiate(FindInScene<TitleView>().transform.Find("Menu/ResetData"), screen, false);
        CheckInside(panel, screen);
        CheckInside((RectTransform)reset, screen);
        CheckInside((RectTransform)reset.Find("Label"), (RectTransform)reset);
        Assert.That(GetBounds((RectTransform)reset).Overlaps(GetBounds(panel)), Is.False);
        var label = reset.Find("Label").GetComponent<TMP_Text>();
        label.ForceMeshUpdate(true, true);
        Assert.That(label.isTextOverflowing, Is.False);
    }

    private void Resize(float width, float height)
    {
        ((RectTransform)_canvas.transform).sizeDelta = new Vector2(width, height);
    }

    private RectTransform CopyPanel()
    {
        var copy = Object.Instantiate(FindInScene<AccountView>(), _canvas.transform, false);
        copy.gameObject.SetActive(true);
        return (RectTransform)copy.transform;
    }

    private T FindInScene<T>() where T : Component
    {
        return _scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<T>(true)).Single();
    }

    // 자식이 모두 경계 안에 있고 서로 겹치지 않는다. 비밀번호 칸 안의 눈 버튼은 따로 확인한다.
    private static void CheckChildren(RectTransform parent, RectTransform border)
    {
        var rows = parent.Cast<RectTransform>().Where(row => row.name != "Reveal").ToArray();
        for (int i = 0; i < rows.Length; i++)
        {
            CheckInside(rows[i], border);
            for (int j = i + 1; j < rows.Length; j++)
            {
                Assert.That(GetBounds(rows[i]).Overlaps(GetBounds(rows[j])), Is.False, $"{rows[i].name}, {rows[j].name}");
            }
        }
    }

    private static void CheckInside(RectTransform target, RectTransform border)
    {
        var rect = GetBounds(target);
        var outer = GetBounds(border);
        Assert.That(rect.xMin, Is.GreaterThanOrEqualTo(outer.xMin - 0.1f), target.name);
        Assert.That(rect.xMax, Is.LessThanOrEqualTo(outer.xMax + 0.1f), target.name);
        Assert.That(rect.yMin, Is.GreaterThanOrEqualTo(outer.yMin - 0.1f), target.name);
        Assert.That(rect.yMax, Is.LessThanOrEqualTo(outer.yMax + 0.1f), target.name);
    }

    private static Rect GetBounds(RectTransform target)
    {
        var corners = new Vector3[4];
        target.GetWorldCorners(corners);
        return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
    }
}
