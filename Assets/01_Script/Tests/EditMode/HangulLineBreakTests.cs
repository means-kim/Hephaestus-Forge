using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;

// 한글 설명이 단어 중간이 아니라 띄어쓰기에서만 줄을 바꾸는지 확인한다.
public class HangulLineBreakTests
{
    private const string FontPath = "Assets/06_Font/Galmuri11 SDF.asset";

    // 폭과 글자 크기는 1920×1080 기준 값이다. 1280×720은 같은 비율로 줄어 줄바꿈 위치가 같다.
    [TestCase("유료 강화 3회마다 무료 강화 1회", 264f, 21f)]
    [TestCase("미끄러짐·대실패 각각 25% 상대 감소, 감소분은 일반 실패로", 264f, 20.25f)]
    [TestCase("실패 5회마다 성공 +1%p, 최대 +10%p", 312f, 23f)]
    [TestCase("참여하지 않아도 모든 게임 기능을 이용할 수 있으며, 타이틀 화면에서 언제든 변경할 수 있습니다.", 980f, 28f)]
    public void WrapsOnlyBetweenWords(string text, float width, float fontSize)
    {
        var canvas = new GameObject("HangulLineBreakTest", typeof(Canvas));
        try
        {
            var label = new GameObject("Label", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            label.transform.SetParent(canvas.transform, false);
            label.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
            label.fontSize = fontSize;
            label.textWrappingMode = TextWrappingModes.Normal;
            label.rectTransform.sizeDelta = new Vector2(width, 400f);
            label.text = text;
            label.ForceMeshUpdate(true, true);

            var info = label.textInfo;
            Assert.Greater(info.lineCount, 1);
            for (int i = 1; i < info.lineCount; i++)
            {
                int first = info.lineInfo[i].firstCharacterIndex;
                Assert.IsTrue(char.IsWhiteSpace(text[first - 1]), $"{i + 1}번째 줄이 단어 중간에서 시작: {text[..first]}");
            }
        }
        finally
        {
            Object.DestroyImmediate(canvas);
        }
    }
}
