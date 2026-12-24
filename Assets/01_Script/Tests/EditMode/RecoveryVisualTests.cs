using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public class RecoveryVisualTests
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;

    [TestCase("Cancel")]
    [TestCase("OnApplicationFocus")]
    [TestCase("OnDisable")]
    [TestCase("Clear")]
    public void RecoveryConfirmationReleasesOnlyItsOwnLock(string exit)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/02_Prefab/GameFlow/Recovery.prefab");
        var instance = Object.Instantiate(prefab);
        try
        {
            var view = instance.GetComponent<RecoveryView>();
            var type = typeof(RecoveryView);
            var requests = new RequestStatusManager();
            type.GetField("_requests", Flags).SetValue(view, requests);
            void Invoke(string method, params object[] args) => type.GetMethod(method, Flags).Invoke(view, args);
            T Field<T>(string name) => (T)type.GetField(name, Flags).GetValue(view);

            var recovery = new RecoveryDto
            {
                Status = "recoverable",
                Shortage = 10,
                FirstAction = new RecoveryActionDto
                {
                    Type = RecoveryActionDto.PurchaseRelic,
                    SlotIndex = 1,
                    RelicId = "R08",
                    EtherCost = 1
                }
            };
            Invoke("ShowRecovery", recovery);
            StringAssert.Contains("10 G", Field<TMPro.TMP_Text>("_shortage").text);
            StringAssert.Contains("상점 2번", Field<TMPro.TMP_Text>("_advice").text);
            Assert.AreSame(Field<CanvasGroup>("_shopGlow"), Field<CanvasGroup>("_glow"));
            Assert.AreEqual(1f, Field<CanvasGroup>("_shopGlow").alpha);
            Assert.IsFalse(requests.IsInputLocked);
            Invoke("Ask");
            Assert.IsTrue(requests.IsInputLocked);
            Invoke("Ask");
            Invoke("ShowRecovery", recovery);
            Assert.IsTrue(Field<GameObject>("_confirmation").activeSelf);
            if (exit == "Cancel")
            {
                Invoke("Cancel");
                Assert.IsTrue(requests.IsInputLocked);
                Invoke("Ask");
                Invoke("Confirm");
                Assert.IsFalse(Field<GameObject>("_confirmation").activeSelf);
            }
            using (requests.LockInput())
            {
                if (exit == "Cancel")
                {
                    Invoke("LateUpdate");
                }
                else if (exit == "OnApplicationFocus")
                {
                    Invoke(exit, false);
                }
                else
                {
                    Invoke(exit);
                }
                Assert.IsTrue(requests.IsInputLocked);
                Assert.IsFalse(view.DismissConfirmation());
            }
            Assert.IsFalse(requests.IsInputLocked);
            Invoke("Confirm");
            Assert.IsFalse(Field<GameObject>("_confirmation").activeSelf);
            Assert.AreEqual(exit == "Cancel" || exit == "OnApplicationFocus", Field<GameObject>("_notice").activeSelf);
            if (exit == "Cancel")
            {
                Invoke("Ask");
                Assert.IsTrue(view.DismissConfirmation());
                Assert.IsFalse(view.DismissConfirmation());
                Invoke("LateUpdate");
                Assert.IsFalse(requests.IsInputLocked);
            }
        }
        finally
        {
            Object.DestroyImmediate(instance);
        }
    }

    // 안내판이 떠 있는 채로 포기를 눌러도 확인창의 두 버튼이 안내판(10)에 가려지지 않아야 한다.
    [Test]
    public void RecoveryConfirmationOpensAboveTutorial()
    {
        var root = new GameObject("Root", typeof(Canvas));
        try
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/02_Prefab/GameFlow/Recovery.prefab");
            var view = Object.Instantiate(prefab, root.transform).GetComponent<RecoveryView>();
            var type = typeof(RecoveryView);
            type.GetField("_requests", Flags).SetValue(view, new RequestStatusManager());
            void Invoke(string method, params object[] args) => type.GetMethod(method, Flags).Invoke(view, args);
            Invoke("ShowRecovery", new RecoveryDto { Status = "recoverable", Shortage = 10 });
            var confirmation = (GameObject)type.GetField("_confirmation", Flags).GetValue(view);

            // 닫았다 다시 열어도 순서가 유지되어야 한다.
            for (int i = 0; i < 2; i++)
            {
                Invoke("Ask");
                var canvas = confirmation.GetComponent<Canvas>();
                Assert.IsTrue(canvas.overrideSorting);
                Assert.That(canvas.sortingOrder, Is.InRange(11, 19));
                Assert.IsNotNull(confirmation.GetComponent<UnityEngine.UI.GraphicRaycaster>());
                Invoke("Cancel");
                Invoke("LateUpdate");
                Assert.IsFalse(confirmation.activeSelf);
            }
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    private static void InvokeView(GameOverView view, string method, params object[] arguments)
    {
        typeof(GameOverView).GetMethod(method, Flags).Invoke(view, arguments);
    }

    [TestCase("store_equipment", "맡겨")]
    [TestCase("swap_equipment", "바꿔")]
    [TestCase("sell_equipment", "팔아")]
    [TestCase("move_relic", "위치")]
    [TestCase("purchase_relic", "구매")]
    [TestCase("refresh_shop", "갱신")]
    public void ShowsFirstActionAndChance(string type, string expected)
    {
        var dto = new RecoveryDto { FirstAction = new RecoveryActionDto { Type = type } };
        StringAssert.Contains(expected, RecoveryText.Advice(dto, "불씨"));
        StringAssert.DoesNotContain("확률", RecoveryText.Advice(dto, null));
        dto.IsChance = true;
        StringAssert.Contains("확률에 따른 회생", RecoveryText.Advice(dto, null));
    }

    [Test]
    public void FirstActionSeparatesPossibleSaleGainAndNetRefund()
    {
        var action = new RecoveryActionDto { Type = RecoveryActionDto.SellEquipment, GoldGain = 1200 };
        var state = new RecoveryDto { FirstAction = action, IsChance = true };
        StringAssert.Contains("최대 +1,200 G", RecoveryText.Advice(state, null));
        state.IsChance = false;
        action.GoldGain = 0;
        StringAssert.Contains("무상 판매", RecoveryText.Advice(state, null));
        action.Type = RecoveryActionDto.PurchaseRelic;
        action.SlotIndex = 1;
        action.ReplaceRelicSlot = 0;
        action.EtherCost = -2;
        StringAssert.Contains("에테르 2개 증가", RecoveryText.Advice(state, "불씨"));
        action.EtherCost = 0;
        StringAssert.Contains("에테르 소모 없음", RecoveryText.Advice(state, "불씨"));
    }

    [Test]
    public void PurchaseDistinguishesShopAndReplacement()
    {
        var action = new RecoveryActionDto
        {
            Type = RecoveryActionDto.PurchaseRelic,
            SlotIndex = 0,
            ReplaceRelicSlot = 2,
            EtherCost = 5
        };
        string advice = RecoveryText.Advice(new RecoveryDto { FirstAction = action }, "불씨");
        StringAssert.Contains("유물 3번", advice);
        StringAssert.Contains("상점 1번", advice);
        StringAssert.Contains("에테르 5", advice);
    }

    // 가장 긴 유물 이름과 큰 금액으로도 경고와 행동이 안내 영역을 넘지 않아야 한다.
    [TestCase("store_equipment", null)]
    [TestCase("swap_equipment", null)]
    [TestCase("sell_equipment", null)]
    [TestCase("move_relic", null)]
    [TestCase("purchase_relic", null)]
    [TestCase("purchase_relic", 4)]
    [TestCase("refresh_shop", null)]
    [TestCase(null, null)]
    public void AdviceFitsNoticeWithLongestValues(string type, int? replace)
    {
        var action = new RecoveryActionDto
        {
            Type = type,
            SlotIndex = 4,
            GoldGain = 999999999999,
            RelicId = "R18",
            ReplaceRelicSlot = replace,
            EtherCost = 123
        };
        var root = new GameObject("Root", typeof(Canvas));
        try
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/02_Prefab/GameFlow/Recovery.prefab");
            var view = Object.Instantiate(prefab, root.transform).GetComponent<RecoveryView>();
            var label = (TMPro.TMP_Text)typeof(RecoveryView).GetField("_advice", Flags).GetValue(view);
            var area = label.rectTransform.rect;
            foreach (bool chance in new[] { true, false })
            {
                var state = new RecoveryDto { FirstAction = type == null ? null : action, IsChance = chance };
                string text = RecoveryText.Advice(state, "헤파이스토스의 심장");
                float height = label.GetPreferredValues(text, area.width, Mathf.Infinity).y;
                Assert.LessOrEqual(height, area.height, text);
            }
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    [Test]
    public void ChancePurchaseKeepsWarningSlotsAndCostInTwoLines()
    {
        var action = new RecoveryActionDto
        {
            Type = RecoveryActionDto.PurchaseRelic,
            SlotIndex = 2,
            ReplaceRelicSlot = 4,
            EtherCost = 12
        };
        var state = new RecoveryDto { FirstAction = action, IsChance = true };
        Assert.AreEqual("확률에 따른 회생 · 보장은 없네. 유물 5번 교체 구매\n상점 3번 불씨 (에테르 12개 소모)",
            RecoveryText.Advice(state, "불씨"));
        action.ReplaceRelicSlot = null;
        action.EtherCost = 0;
        Assert.AreEqual("확률에 따른 회생 · 보장은 없네. 유물 구매\n상점 3번 불씨 (에테르 소모 없음)",
            RecoveryText.Advice(state, "불씨"));
    }

    [Test]
    public void ShortagePulseReturnsToOriginalSize()
    {
        Assert.That(RecoveryView.ShortageScale(0), Is.EqualTo(1));
        Assert.That(RecoveryView.ShortageScale(0.175f), Is.GreaterThan(1));
        Assert.That(RecoveryView.ShortageScale(0.35f), Is.EqualTo(1).Within(0.0001f));
        Assert.That(RecoveryView.ShortageScale(8), Is.EqualTo(1).Within(0.0001f));
    }

    [TestCase(1.8f, 0)]
    [TestCase(1.925f, 1)]
    [TestCase(2.05f, 0)]
    [TestCase(2.175f, 1)]
    [TestCase(2.3f, 0)]
    [TestCase(3f, 0)]
    public void EmbersPulseTwiceBeforeBlackout(float age, float alpha)
    {
        Assert.AreEqual(alpha, GameOverView.EmberPulse(age), 0.0001f);
    }

    [TestCase(0.5f, 1, 0)]
    [TestCase(0.85f, 0.5f, 0)]
    [TestCase(1.2f, 0, 0)]
    [TestCase(2.7f, 0, 0)]
    [TestCase(2.85f, 0, 0.5f)]
    [TestCase(3, 0, 1)]
    public void LavaStopsBeforeCaptionAppears(float age, float speed, float alpha)
    {
        Assert.That(GameOverView.Duration, Is.EqualTo(3));
        Assert.That(GameOverView.LavaSpeed(age), Is.EqualTo(speed).Within(0.0001f));
        Assert.That(GameOverView.CaptionAlpha(age), Is.EqualTo(alpha).Within(0.0001f));
    }

    [Test]
    public void GameOverIgnoresBackgroundAndFirstResumeFrame()
    {
        var root = new GameObject("GameOver");
        try
        {
            var view = root.AddComponent<GameOverView>();
            var method = typeof(GameOverView).GetMethod("CanAdvance", Flags);
            bool CanAdvance(bool focused) => (bool)method.Invoke(view, new object[] { focused });

            Assert.IsFalse(CanAdvance(false));
            Assert.IsFalse(CanAdvance(true));
            Assert.IsTrue(CanAdvance(true));
            InvokeView(view, "OnApplicationPause", true);
            Assert.IsFalse(CanAdvance(true));
            InvokeView(view, "OnApplicationPause", false);
            Assert.IsFalse(CanAdvance(true));
            Assert.IsTrue(CanAdvance(true));
            InvokeView(view, "OnApplicationFocus", false);
            InvokeView(view, "OnApplicationFocus", true);
            Assert.IsFalse(CanAdvance(true));
            Assert.IsTrue(CanAdvance(true));
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    [TestCase(true)]
    [TestCase(false)]
    public void GameOverEffectsWaitForBothResumeSignals(bool focusFirst)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/02_Prefab/GameFlow/GameOver.prefab");
        var instance = Object.Instantiate(prefab);
        try
        {
            instance.SetActive(true);
            var view = instance.GetComponent<GameOverView>();
            var lava = new GameObject("Lava").AddComponent<Animator>();
            lava.transform.SetParent(instance.transform);
            lava.speed = 2;
            typeof(GameOverView).GetField("_lava", Flags).SetValue(view, lava);
            var requests = new RequestStatusManager();
            view.Play(requests, 99);
            InvokeView(view, "OnApplicationFocus", true);
            InvokeView(view, "OnApplicationFocus", false);
            InvokeView(view, "OnApplicationPause", true);
            Assert.AreEqual(0, lava.speed);
            InvokeView(view, focusFirst ? "OnApplicationFocus" : "OnApplicationPause", focusFirst);
            Assert.AreEqual(0, lava.speed);
            Assert.IsTrue(requests.IsInputLocked);
            InvokeView(view, focusFirst ? "OnApplicationPause" : "OnApplicationFocus", !focusFirst);
            Assert.AreEqual(2, lava.speed);

            InvokeView(view, "OnApplicationFocus", false);
            InvokeView(view, "OnDisable");
            Assert.AreEqual(2, lava.speed);
            Assert.IsFalse(requests.IsInputLocked);
            InvokeView(view, "OnApplicationFocus", true);
            var advance = typeof(GameOverView).GetMethod("CanAdvance", Flags);
            Assert.IsTrue((bool)advance.Invoke(view, new object[] { true }));
        }
        finally
        {
            Object.DestroyImmediate(instance);
        }
    }

    [TestCase(10)]
    [TestCase(30)]
    [TestCase(60)]
    [TestCase(120)]
    public void GameOverReleasesInputOnThreeSecondBoundary(int fps)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/02_Prefab/GameFlow/GameOver.prefab");
        var instance = Object.Instantiate(prefab);
        try
        {
            instance.SetActive(true);
            var view = instance.GetComponent<GameOverView>();
            var requests = new RequestStatusManager();
            int finished = 0;
            view.Finished += () => finished++;
            view.Play(requests, 99);
            for (int frame = 1; frame < 3 * fps; frame++)
            {
                InvokeView(view, "Advance", 1f / fps);
            }
            Assert.IsTrue(requests.IsInputLocked);
            Assert.AreEqual(0, finished);
            InvokeView(view, "Advance", 1f / fps);
            Assert.IsFalse(requests.IsInputLocked);
            Assert.AreEqual(1, finished);
        }
        finally
        {
            Object.DestroyImmediate(instance);
        }
    }

    [TestCase(true)]
    [TestCase(false)]
    public void GameOverWithoutSceneEffectsReleasesWaiterOnce(bool active)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/02_Prefab/GameFlow/GameOver.prefab");
        var instance = Object.Instantiate(prefab);
        try
        {
            instance.SetActive(active);
            var view = instance.GetComponent<GameOverView>();
            var requests = new RequestStatusManager();
            int finished = 0;
            view.Finished += () => finished++;
            view.Play(requests, 99);
            Assert.AreEqual(active, requests.IsInputLocked);
            if (active)
            {
                InvokeView(view, "OnDisable");
                InvokeView(view, "OnDisable");
            }
            Assert.IsFalse(requests.IsInputLocked);
            Assert.AreEqual(1, finished);
        }
        finally
        {
            Object.DestroyImmediate(instance);
        }
    }

    [TestCase(5)]
    [TestCase(15)]
    [TestCase(30)]
    [TestCase(50)]
    [TestCase(75)]
    [TestCase(99)]
    public void FarewellChangesAtMilestone(int level)
    {
        Assert.AreNotEqual(RecoveryText.Farewell(level - 1), RecoveryText.Farewell(level));
    }
}
