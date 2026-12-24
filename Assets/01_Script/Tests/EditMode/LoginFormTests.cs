using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

// 로그인 프리팹의 키 이동 순서와 비밀번호 보기를 확인한다.
public class LoginFormTests
{
    private const BindingFlags Members = BindingFlags.Instance | BindingFlags.NonPublic;

    private GameObject _root;

    [SetUp]
    public void SetUp()
    {
        _root = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/02_Prefab/Core/Login.prefab"));
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(_root);
    }

    [TestCase("SignInView", "IdInput,PasswordInput,Reveal,SignInButton,OpenSignUpButton,BackButton")]
    [TestCase("SignUpView", "IdInput,PasswordInput,Reveal,PasswordConfirmInput,SignUpButton,BackButton")]
    public void Tab은_양식_안에서만_돌고_방향키도_밖으로_나가지_않는다(string name, string order)
    {
        var form = _root.transform.Find("Frame/" + name);
        var keys = form.GetComponent<FormKeyNavigation>();
        typeof(FormKeyNavigation).GetMethod("Awake", Members).Invoke(keys, null);
        string[] names = order.Split(',');
        for (int i = 0; i < names.Length; i++)
        {
            var item = form.Find(names[i]).GetComponent<Selectable>();
            Assert.That(keys.GetNext(item.gameObject, 1).name, Is.EqualTo(names[(i + 1) % names.Length]));
            Assert.That(keys.GetNext(item.gameObject, -1).name, Is.EqualTo(names[(i + names.Length - 1) % names.Length]));
            Assert.That(item.navigation.mode, Is.EqualTo(Navigation.Mode.Explicit));
            Assert.That(item.navigation.selectOnUp?.name, Is.EqualTo(i > 0 ? names[i - 1] : null));
            Assert.That(item.navigation.selectOnDown?.name, Is.EqualTo(i < names.Length - 1 ? names[i + 1] : null));
        }
        Assert.That(keys.GetNext(null, 1).name, Is.EqualTo("IdInput"));
    }

    [TestCase("SignInView", "PasswordInput")]
    [TestCase("SignUpView", "PasswordInput,PasswordConfirmInput")]
    public void 눈_버튼은_비밀번호를_보이고_다시_누르면_가린다(string name, string inputs)
    {
        var form = _root.transform.Find("Frame/" + name);
        var reveal = form.GetComponent<PasswordRevealView>();
        var icon = form.Find("Reveal").GetComponent<Image>();
        var button = form.Find("Reveal").GetComponent<Button>();
        reveal.Initialize();
        reveal.Hide();
        Check(TMP_InputField.ContentType.Password, "AC02_Eye");
        button.onClick.Invoke();
        Check(TMP_InputField.ContentType.Standard, "AC03_EyeOff");
        button.onClick.Invoke();
        Check(TMP_InputField.ContentType.Password, "AC02_Eye");

        void Check(TMP_InputField.ContentType type, string sprite)
        {
            Assert.That(icon.sprite.name, Is.EqualTo(sprite));
            foreach (string input in inputs.Split(','))
            {
                Assert.That(form.Find(input).GetComponent<TMP_InputField>().contentType, Is.EqualTo(type), input);
            }
        }
    }

    // Enter는 빈 칸이 있으면 요청을 보내지 않는다.
    [Test]
    public void 빈_칸이_있을_때_Enter는_로그인을_보내지_않는다()
    {
        var view = _root.GetComponentInChildren<SignInView>(true);
        view.Initialize(null);
        view.Show("다시 로그인해 주세요.");
        var id = view.transform.Find("IdInput").GetComponent<TMP_InputField>();
        var message = view.transform.Find("MessageText").GetComponent<TMP_Text>();
        id.text = "tester";
        id.onSubmit.Invoke(id.text);
        Assert.That(view.IsBusy, Is.False);
        Assert.That(message.text, Is.EqualTo("다시 로그인해 주세요."));
    }
}
