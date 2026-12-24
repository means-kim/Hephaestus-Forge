using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class ShopMiniTests
{
    [Test]
    public void SoldIconsUseGrayscaleAndRecoverOriginalMaterialOnRefresh()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/02_Prefab/Shop/Shop.prefab");
        var root = new GameObject("ShopTest");
        root.SetActive(false);
        try
        {
            var shop = Object.Instantiate(prefab, root.transform);
            var products = shop.GetComponentsInChildren<ShopProductView>(true);
            Assert.AreEqual(6, products.Length);
            var grade = new RelicGradeDto { ColorHex = "#FFFFFF" };
            var card = new ShopCard { Slot = new ShopSlotDto(), Relic = new RelicDto { Price = 1 } };
            var fresh = new ShopMiniOffer(card, grade, false);
            card.Slot.IsPurchased = true;
            var sold = new ShopMiniOffer(card, grade, false);
            foreach (var product in products)
            {
                var icon = (Image)new SerializedObject(product).FindProperty("_icon").objectReferenceValue;
                var original = icon.material;
                product.Draw(sold, icon.sprite);
                Assert.AreEqual("Hephaestus/ShopSoldIcon", icon.material.shader.name);
                Assert.IsFalse(ShaderUtil.ShaderHasError(icon.material.shader));
                product.Draw(fresh, icon.sprite);
                Assert.AreSame(original, icon.material);
            }
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    [Test]
    public void LeavingTabDiscardsHeldShopPressWithoutBlockingFreshClick()
    {
        var root = new GameObject("Shop", typeof(ShopPopupView));
        try
        {
            var target = new GameObject("Confirm", typeof(Button));
            target.transform.SetParent(root.transform);
            ShopActionHint.Bind(target.GetComponent<Button>(), _ => { }, () => "");
            var hint = target.GetComponent<ShopActionHint>();
            var data = new PointerEventData(null) { eligibleForClick = true };
            hint.OnPointerDown(data);
            Assert.IsTrue(data.eligibleForClick);
            var cancel = typeof(ShopPopupView).GetMethod("CancelPendingInput", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(cancel);
            cancel.Invoke(root.GetComponent<ShopPopupView>(), null);
            Assert.IsFalse(data.eligibleForClick);
            hint.OnPointerUp(data);

            data.eligibleForClick = true;
            hint.OnPointerDown(data);
            Assert.IsTrue(data.eligibleForClick);
            hint.OnPointerUp(data);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    [TestCase(2, "R02", false)]
    [TestCase(2, "R01", false)]
    [TestCase(1, "R02", false)]
    [TestCase(1, "R01", true)]
    public void HeldPurchaseOnlySurvivesSameOffer(long version, string relicId, bool eligible)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/02_Prefab/Shop/Shop.prefab");
        var view = Object.Instantiate(prefab.GetComponentInChildren<ShopCardView>(true));
        try
        {
            var purchase = (Button)new SerializedObject(view).FindProperty("_purchase").objectReferenceValue;
            ShopActionHint.Bind(purchase, _ => { }, () => "");
            var hint = purchase.GetComponent<ShopActionHint>();
            var card = new ShopCard
            {
                Slot = new ShopSlotDto { RelicId = "R01" },
                Relic = new RelicDto { Name = "상품", Price = 1 }
            };
            card.Evaluate(false, true, 1);
            view.Show(card, 1);
            var data = new PointerEventData(null) { eligibleForClick = true };
            hint.OnPointerDown(data);
            Assert.IsTrue(data.eligibleForClick);

            card.Slot.RelicId = relicId;
            view.Show(card, version);
            Assert.AreEqual(eligible, data.eligibleForClick);
            hint.OnPointerUp(data);

            data.eligibleForClick = true;
            hint.OnPointerDown(data);
            Assert.IsTrue(data.eligibleForClick);
            hint.OnPointerUp(data);
        }
        finally
        {
            Object.DestroyImmediate(view.gameObject);
        }
    }

    [Test]
    public void BlockedPressCannotBecomePurchaseBeforePointerUp()
    {
        var target = new GameObject("Purchase", typeof(Button));
        try
        {
            var button = target.GetComponent<Button>();
            bool ready = false;
            int notices = 0;
            ShopShortageView.Bind(button, () => notices++);
            ShopActionHint.Bind(button, _ => { }, () => "", () => ready);
            var hint = target.GetComponent<ShopActionHint>();
            var shortage = target.GetComponent<ShopShortageView>();
            var data = new PointerEventData(null)
            {
                eligibleForClick = true,
                pointerCurrentRaycast = new RaycastResult { gameObject = target }
            };
            hint.OnPointerDown(data);
            ready = true;
            Assert.IsFalse(data.eligibleForClick);
            shortage.OnPointerUp(data);

            button.interactable = false;
            data.eligibleForClick = true;
            hint.OnPointerDown(data);
            Assert.IsFalse(data.eligibleForClick);
            shortage.OnPointerUp(data);
            Assert.AreEqual(1, notices);

            button.interactable = true;
            data.eligibleForClick = true;
            hint.OnPointerDown(data);
            Assert.IsTrue(data.eligibleForClick);
        }
        finally
        {
            Object.DestroyImmediate(target);
        }
    }

    [Test]
    public void PopupFitsLongEffectAndTwoSynergiesInsideEachDescription()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/02_Prefab/Shop/Shop.prefab");
        var cards = prefab.GetComponentsInChildren<ShopCardView>(true);
        Assert.AreEqual(3, cards.Length);
        var card = new ShopCard
        {
            Slot = new ShopSlotDto(),
            Relic = new RelicDto
            {
                Name = "행운의 청동 동전",
                Price = 1,
                EffectText = "미끄러짐·대실패 각각 25% 상대 감소, 감소분은 일반 실패로"
            },
            Candidates = new[] { "SYNERGY_01", "SYNERGY_02" }
        };
        card.Evaluate(false, true, 0);
        var canvas = new GameObject("ShopTest", typeof(Canvas));
        try
        {
            foreach (var source in cards)
            {
                var view = Object.Instantiate(source, canvas.transform, false);
                var description = (TMP_Text)new SerializedObject(view)
                    .FindProperty("_description").objectReferenceValue;
                float originalSize = description.fontSize;
                view.Bind(() => { }, () => { });
                view.Show(card);
                description.ForceMeshUpdate(true, true);
                StringAssert.Contains(card.Relic.EffectText, description.text);
                StringAssert.EndsWith("\n시너지 완성 가능", description.text);
                StringAssert.DoesNotContain("SYNERGY_", description.text);
                Assert.IsTrue(description.enableAutoSizing);
                Assert.That(description.fontSize, Is.InRange(description.fontSizeMin, originalSize));
                Assert.IsFalse(description.isTextOverflowing);
                Assert.LessOrEqual(description.textBounds.size.y, description.rectTransform.rect.height);
            }
        }
        finally
        {
            Object.DestroyImmediate(canvas);
        }
    }

    [TestCase("대장장이의 부적", false)]
    [TestCase("행운의 청동 동전", true)]
    public void PopupShowsPriceLineOnlyForUnsoldShortage(string name, bool purchased)
    {
        var card = new ShopCard
        {
            Slot = new ShopSlotDto { IsPurchased = purchased },
            Relic = new RelicDto { Name = name, Price = 1, EffectText = "효과" }
        };
        card.Evaluate(purchased, true, 0);
        string price = purchased ? "1 에테르" : "<color=#FF6666>1 에테르</color>";
        Assert.AreEqual(purchased ? "효과" : $"{price}\n효과", card.Description());
        var mini = new ShopMiniOffer(card, new RelicGradeDto { Name = "일반" }, false);
        Assert.AreEqual($"일반 · {name} · <nobr>{price}</nobr>\n효과", mini.Tooltip);
        Assert.AreEqual(purchased ? "구매 완료" : price, mini.Label);
    }

    [TestCase(0, "")]
    [TestCase(0, "\n갱신 · 1 에테르\n첫 새 상품\n일반 70% · 희귀 25% · 전설 5%")]
    [TestCase(1, "")]
    public void TooltipKeepsPriceAndUnitOnOneLine(int ether, string refreshInfo)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/02_Prefab/Shop/Shop.prefab");
        var source = prefab.GetComponentInChildren<ShopMiniView>(true);
        var original = (TMP_Text)new SerializedObject(source).FindProperty("_tooltip").objectReferenceValue;
        var card = new ShopCard
        {
            Slot = new ShopSlotDto(),
            Relic = new RelicDto { Name = "불굴의 쐐기", Price = 1, EffectText = "실패 5회마다 성공 +1%p, 최대 +10%p" }
        };
        card.Evaluate(false, true, ether);
        var canvas = new GameObject("ShopTest", typeof(Canvas));
        try
        {
            var tooltip = Object.Instantiate(original, canvas.transform, false);
            tooltip.gameObject.SetActive(true);
            // ShopMiniView.Bind가 갱신 정보를 위해 넓히는 높이다.
            tooltip.rectTransform.sizeDelta += new Vector2(0, 136);
            tooltip.text = new ShopMiniOffer(card, new RelicGradeDto { Name = "일반" }, false).Tooltip + refreshInfo;
            tooltip.ForceMeshUpdate(true, true);
            string parsed = tooltip.GetParsedText();
            int price = parsed.IndexOf("1 에테르", System.StringComparison.Ordinal);
            Assert.GreaterOrEqual(price, 0);
            var characters = tooltip.textInfo.characterInfo;
            Assert.AreEqual(characters[price].lineNumber, characters[price + 4].lineNumber);
            Assert.IsFalse(tooltip.isTextOverflowing);
        }
        finally
        {
            Object.DestroyImmediate(canvas);
        }
    }

    [Test]
    public void TooltipBackCoversLongestTextWithoutBlockingInput()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/02_Prefab/Shop/Shop.prefab");
        var canvas = new GameObject("ShopTest", typeof(Canvas));
        try
        {
            var shop = Object.Instantiate(prefab, canvas.transform, false);
            var popup = shop.GetComponentInChildren<ShopPopupView>(true);
            var longest = new ShopCard
            {
                Slot = new ShopSlotDto(),
                Relic = new RelicDto
                {
                    Name = "하데스의 계약서",
                    Grade = "legendary",
                    Price = 10,
                    EffectText = "파괴를 현재 단계 20% 하락으로 대체(장비당 1회), 비용 +45%"
                },
                Candidates = new[] { "S05" }
            };
            var brief = new ShopCard
            {
                Slot = new ShopSlotDto(),
                Relic = new RelicDto { Name = "행운의 청동 동전", Price = 1, EffectText = "성공 확률 +5%p" }
            };
            longest.Evaluate(false, true, 0);
            brief.Evaluate(false, true, 0);
            const string Info = "갱신 · 1 에테르\n첫 새 상품\n"
                + "<nobr>일반 45.00%</nobr> / <nobr>희귀 40.00%</nobr> / <nobr>전설 15.00%</nobr>";
            var views = shop.GetComponentsInChildren<ShopMiniView>(true);
            Assert.AreEqual(3, views.Length);
            foreach (var view in views)
            {
                view.Bind(popup, _ => null, _ => new RelicGradeDto { Name = "전설", ColorHex = "#FFFFFF" });
                var tooltip = (TMP_Text)new SerializedObject(view).FindProperty("_tooltip").objectReferenceValue;
                var back = tooltip.transform.parent.Find("TooltipBack").GetComponent<Image>();
                view.Draw(longest, false, false, Info);
                Assert.IsFalse(back.gameObject.activeSelf);

                view.OnPointerEnter(null);
                Assert.IsTrue(back.gameObject.activeSelf);
                Assert.IsFalse(back.raycastTarget);
                Assert.IsFalse(tooltip.raycastTarget);
                Assert.Less(back.transform.GetSiblingIndex(), tooltip.transform.GetSiblingIndex());
                AssertCovered(view, tooltip, back);
                string parsed = tooltip.GetParsedText();
                foreach (string odds in new[] { "일반 45.00%", "희귀 40.00%", "전설 15.00%" })
                {
                    int first = parsed.IndexOf(odds, System.StringComparison.Ordinal);
                    Assert.GreaterOrEqual(first, 0);
                    var characters = tooltip.textInfo.characterInfo;
                    Assert.AreEqual(characters[first].lineNumber, characters[first + odds.Length - 1].lineNumber);
                }
                // 1280×720에서도 글자가 12픽셀 아래로 줄지 않는 크기다.
                Assert.GreaterOrEqual(tooltip.fontSize, 18f);
                float tall = back.rectTransform.rect.height;

                // 보는 동안 상품이 바뀌어도 배경이 새 글자에 맞아야 한다.
                view.Draw(brief, false, false, Info);
                AssertCovered(view, tooltip, back);
                Assert.Less(back.rectTransform.rect.height, tall);

                view.OnPointerExit(null);
                Assert.IsFalse(back.gameObject.activeSelf);
                Assert.IsFalse(tooltip.gameObject.activeSelf);
            }
        }
        finally
        {
            Object.DestroyImmediate(canvas);
        }
    }

    private static void AssertCovered(ShopMiniView view, TMP_Text tooltip, Image back)
    {
        Assert.IsFalse(tooltip.isTextOverflowing);
        var parent = tooltip.transform.parent;
        var text = tooltip.textBounds;
        Vector2 min = parent.InverseTransformPoint(tooltip.transform.TransformPoint(text.min));
        Vector2 max = parent.InverseTransformPoint(tooltip.transform.TransformPoint(text.max));
        var rect = back.rectTransform.rect;
        // 말풍선은 꼬리가 위로 가도록 뒤집혀 있어 두 모서리의 위아래를 다시 정한다.
        Vector2 first = parent.InverseTransformPoint(back.transform.TransformPoint(rect.min));
        Vector2 second = parent.InverseTransformPoint(back.transform.TransformPoint(rect.max));
        Vector2 low = Vector2.Min(first, second);
        Vector2 high = Vector2.Max(first, second);
        Assert.AreEqual("UI03_Tip", back.sprite.name);
        Assert.LessOrEqual(low.x, min.x);
        Assert.LessOrEqual(low.y, min.y);
        Assert.GreaterOrEqual(high.x, max.x);
        Assert.GreaterOrEqual(high.y, max.y);
        Assert.LessOrEqual(rect.width, tooltip.rectTransform.rect.width + 24.1f);
        Assert.LessOrEqual(high.y, ((RectTransform)view.transform).rect.yMin);
    }

    // SHP-TC-63, 65~67. 잠금은 가격과 구매 조건을 바꾸지 않는다.
    [TestCase(false)]
    [TestCase(true)]
    public void MiniAndPopupAgreeOnShortageAndClearItAfterPayment(bool locked)
    {
        var card = new ShopCard
        {
            Slot = new ShopSlotDto { IsLocked = locked },
            Relic = new RelicDto { Name = "시험", Price = 8, EffectText = "성공 확률 +5%p" }
        };
        var grade = new RelicGradeDto { Name = "희귀", ColorHex = "#3456AB" };
        card.Evaluate(false, true, 3);
        var poor = new ShopMiniOffer(card, grade, false);
        Assert.AreEqual(5, card.Missing);
        Assert.AreEqual("<color=#FF6666>8 에테르</color>", poor.Label);
        StringAssert.Contains(poor.Label, poor.Tooltip);
        StringAssert.Contains(card.Relic.EffectText, poor.Tooltip);
        Assert.AreEqual(grade.ColorHex, poor.Border);

        card.Evaluate(false, true, 8);
        var ready = new ShopMiniOffer(card, grade, false);
        Assert.AreEqual("8 에테르", ready.Label);
        StringAssert.DoesNotContain("<color", ready.Tooltip);
        Assert.AreEqual(0, card.Missing);
        card.Slot.IsPurchased = true;
        card.Evaluate(false, true, 0);
        Assert.AreEqual("구매 완료", new ShopMiniOffer(card, grade, false).Label);
    }

    [Test]
    public void ShortPriceGetsReadableBackOnlyWhileUnaffordable()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/02_Prefab/Shop/Shop.prefab");
        var root = new GameObject("ShopTest");
        root.SetActive(false);
        try
        {
            var shop = Object.Instantiate(prefab, root.transform);
            var popup = shop.GetComponentInChildren<ShopPopupView>(true);
            var card = new ShopCard
            {
                Slot = new ShopSlotDto(),
                Relic = new RelicDto { Name = "시험", Price = 8, EffectText = "효과" }
            };
            foreach (var view in shop.GetComponentsInChildren<ShopMiniView>(true))
            {
                view.Bind(popup, _ => null, _ => new RelicGradeDto { Name = "희귀", ColorHex = "#3456AB" });
                var price = (TMP_Text)new SerializedObject(view).FindProperty("_price").objectReferenceValue;
                Transform Back() => price.transform.parent.Find("PriceBack");
                card.Evaluate(false, true, 8);
                view.Draw(card, false, false, "");
                Assert.IsNull(Back());

                card.Evaluate(false, true, 3);
                view.Draw(card, false, false, "");
                view.Draw(card, false, false, "");
                var back = Back().GetComponent<Image>();
                Assert.IsTrue(back.enabled);
                Assert.IsFalse(back.raycastTarget);
                Assert.Less(back.transform.GetSiblingIndex(), price.transform.GetSiblingIndex());
                Assert.LessOrEqual(back.rectTransform.rect.width, price.rectTransform.rect.width);
                ColorUtility.TryParseHtmlString("#984935", out var plate);
                ColorUtility.TryParseHtmlString("#FF6666", out var red);
                Assert.Less(Contrast(red, plate), 4.5f);
                Assert.GreaterOrEqual(Contrast(red, Over(plate, back.color, back.color.a)), 4.5f);

                card.Evaluate(false, true, 8);
                view.Draw(card, false, false, "");
                Assert.IsFalse(back.enabled);
            }
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    [Test]
    public void DisabledPurchaseLabelStaysReadableAndRestoresColor()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/02_Prefab/Shop/Shop.prefab");
        var view = Object.Instantiate(prefab.GetComponentInChildren<ShopCardView>(true));
        try
        {
            var fields = new SerializedObject(view);
            var purchase = (Button)fields.FindProperty("_purchase").objectReferenceValue;
            var label = (TMP_Text)fields.FindProperty("_purchaseLabel").objectReferenceValue;
            var original = label.color;
            var card = new ShopCard
            {
                Slot = new ShopSlotDto(),
                Relic = new RelicDto { Name = "시험", Price = 8, EffectText = "효과" }
            };
            card.Evaluate(false, true, 3);
            view.Show(card);
            Assert.AreEqual("5 에테르 부족", label.text);
            // UI07_Sale 중앙색에 버튼의 비활성 색을 곱하고 PN05_Card 중앙색 위에 겹친 색이다.
            var tint = purchase.colors.disabledColor;
            var button = (((Color)new Color32(255, 185, 52, 255)).linear * tint.linear).gamma;
            var behind = Over(new Color32(66, 41, 66, 255), button, tint.a);
            Assert.Less(Contrast(original, behind), 4.5f);
            Assert.GreaterOrEqual(Contrast(label.color, behind), 4.5f);

            card.Evaluate(false, true, 8);
            view.Show(card);
            Assert.AreEqual("구매", label.text);
            Assert.AreEqual(original, label.color);
        }
        finally
        {
            Object.DestroyImmediate(view.gameObject);
        }
    }

    [TestCase("common", 8, true, "구매", "UI07_Sale", "UI14_Relic_1")]
    [TestCase("rare", 8, false, "교체 구매", "UI08_Confirm", "UI14_Relic_2")]
    [TestCase("legendary", 3, true, "5 에테르 부족", "UI07_Sale", "UI14_Relic_3")]
    public void PopupCardFollowsMockupForGradePriceAndLock(string grade, int ether, bool space, string text, string plate, string frame)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/02_Prefab/Shop/Shop.prefab");
        var view = Object.Instantiate(prefab.GetComponentInChildren<ShopCardView>(true));
        try
        {
            var fields = new SerializedObject(view);
            T Get<T>(string name) where T : Object => (T)fields.FindProperty(name).objectReferenceValue;
            var card = new ShopCard
            {
                Slot = new ShopSlotDto(),
                Relic = new RelicDto { Name = "시험", Grade = grade, Price = 8, EffectText = "효과" },
                Choices = space ? System.Array.Empty<ShopReplacement>() : new[] { new ShopReplacement(new RelicMovePreview(), ether, 8, 999) }
            };
            card.Evaluate(false, space, ether);
            view.Show(card);
            bool sellable = ether >= 8;
            Assert.AreEqual("시험", Get<TMP_Text>("_name").text);
            Assert.AreEqual(text, Get<TMP_Text>("_purchaseLabel").text);
            Assert.AreEqual("8", Get<TMP_Text>("_price").text);
            Assert.AreEqual(sellable, Get<TMP_Text>("_price").gameObject.activeSelf);
            Assert.AreEqual(sellable, Get<GameObject>("_priceIcon").activeSelf);
            Assert.AreEqual(plate, Get<Button>("_purchase").image.sprite.name);
            Assert.AreEqual(frame, Get<Image>("_frame").sprite.name);
            Assert.AreEqual("IC12_Unlock", Get<Button>("_toggle").image.sprite.name);

            card.Slot.IsLocked = true;
            view.Show(card);
            Assert.AreEqual("IC11_Lock", Get<Button>("_toggle").image.sprite.name);
        }
        finally
        {
            Object.DestroyImmediate(view.gameObject);
        }
    }

    [Test]
    public void PopupKeepsBothCloseButtonsAndFitsSmallestCanvas()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/02_Prefab/Shop/Shop.prefab");
        var surface = (RectTransform)prefab.transform.Find("Popup/Surface");
        foreach (string name in new[] { "Close", "CloseButton" })
        {
            var click = surface.Find(name).GetComponent<Button>().onClick;
            Assert.AreEqual(1, click.GetPersistentEventCount());
            Assert.AreEqual("Close", click.GetPersistentMethodName(0));
        }
        // 16:9는 1920×1080, 1440×1080은 약 1662×1247인 캔버스다. 둘 다 들어가야 한다.
        foreach (RectTransform child in surface)
        {
            var half = child.sizeDelta / 2;
            Assert.LessOrEqual(Mathf.Abs(child.anchoredPosition.x) + half.x, 830, child.name);
            Assert.LessOrEqual(Mathf.Abs(child.anchoredPosition.y) + half.y, 540, child.name);
        }

        // 카드가 안쪽 기둥을 덮지 않고, 하늘 판의 양끝은 기둥 몸통 뒤에 숨는다.
        var cards = (RectTransform)surface.Find("Cards");
        float edge = 0;
        foreach (RectTransform card in cards)
        {
            edge = Mathf.Max(edge, Mathf.Abs(card.anchoredPosition.x) + card.sizeDelta.x / 2);
        }
        foreach (string name in new[] { "PillarLeft", "PillarRight" })
        {
            var pillar = (RectTransform)surface.Find(name);
            var column = (RectTransform)pillar.Find("Column");
            float center = Mathf.Abs(pillar.anchoredPosition.x);
            Assert.Less(edge, center - pillar.sizeDelta.x / 2, name);
            float inner = Mathf.Abs(pillar.anchoredPosition.x + column.anchoredPosition.x) - column.sizeDelta.x / 2;
            float sky = ((RectTransform)surface.Find("Sky")).sizeDelta.x / 2;
            Assert.That(sky, Is.InRange(inner, inner + column.sizeDelta.x), name);
        }
    }

    [Test]
    public void LongestButtonTextKeepsSideMargin()
    {
        const float Margin = 30f;
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/02_Prefab/Shop/Shop.prefab");
        var canvas = new GameObject("ShopTest", typeof(Canvas));
        try
        {
            var popup = Object.Instantiate(prefab, canvas.transform, false).transform.Find("Popup");
            var confirm = (RectTransform)popup.Find("Replace/Surface/Confirm");
            float width = confirm.GetComponentInChildren<TMP_Text>(true).GetPreferredValues("대상 선택 필요").x;
            Assert.LessOrEqual(width + Margin * 2, confirm.sizeDelta.x);

            foreach (Transform card in popup.Find("Surface/Cards"))
            {
                var buy = (RectTransform)card.Find("Buy");
                float content = buy.Find("Label").GetComponent<TMP_Text>().GetPreferredValues("교체 구매").x
                    + buy.Find("Price").GetComponent<TMP_Text>().GetPreferredValues("10").x
                    + buy.Find("EtherIcon").GetComponent<LayoutElement>().preferredWidth
                    + buy.GetComponent<HorizontalLayoutGroup>().spacing * 2;
                Assert.LessOrEqual(content + Margin * 2, buy.sizeDelta.x);
            }
        }
        finally
        {
            Object.DestroyImmediate(canvas);
        }
    }

    // 실제 유물 설명에 가격 줄과 시너지 줄이 모두 붙어도 스크롤 없이 끝까지 보여야 한다.
    [TestCase(false)]
    [TestCase(true)]
    public void EveryRelicDescriptionIsFullyVisibleWithExtraLines(bool equipped)
    {
        string path = Path.Combine(Application.dataPath, "../supabase/migrations/20261222153000_relic_rules.sql");
        var relics = Regex.Matches(File.ReadAllText(path), @"'relic', *'relics', *\d+, *'(\{.*\})'")
            .Cast<Match>().Select(match => JsonSerializer.Deserialize<RelicDto>(match.Groups[1].Value)).ToArray();
        Assert.AreEqual(20, relics.Length);
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/02_Prefab/Shop/Shop.prefab");
        var canvas = new GameObject("ShopTest", typeof(Canvas));
        try
        {
            var shop = Object.Instantiate(prefab, canvas.transform, false);
            foreach (var view in shop.GetComponentsInChildren<ShopCardView>(true))
            {
                var label = (TMP_Text)new SerializedObject(view).FindProperty("_description").objectReferenceValue;
                float height = ((RectTransform)label.transform.parent).rect.height;
                view.Bind(() => { }, () => { });
                // 자동 축소에 기대지 않고 원래 글자 크기로 높이를 잰다.
                label.enableAutoSizing = false;
                foreach (var relic in relics)
                {
                    var card = new ShopCard
                    {
                        Slot = new ShopSlotDto { RelicId = relic.RelicId },
                        Relic = relic,
                        Candidates = new[] { "S01" }
                    };
                    card.Evaluate(equipped, true, 0);
                    view.Show(card);
                    StringAssert.Contains($"{relic.Price} 에테르", label.text);
                    StringAssert.EndsWith("\n시너지 완성 가능", label.text);
                    float needed = label.GetPreferredValues(label.text, label.rectTransform.rect.width, 0).y;
                    Assert.Greater(needed, 0);
                    Assert.LessOrEqual(needed, height, $"{relic.RelicId} {relic.Name}");
                }
            }
        }
        finally
        {
            Object.DestroyImmediate(canvas);
        }
    }

    private static float Contrast(Color first, Color second)
    {
        float a = Luminance(first);
        float b = Luminance(second);
        return (Mathf.Max(a, b) + 0.05f) / (Mathf.Min(a, b) + 0.05f);
    }

    // 프로젝트가 Linear 색 공간이라 반투명 색도 선형 값으로 섞인다.
    private static Color Over(Color back, Color front, float alpha) =>
        Color.Lerp(back.linear, front.linear, alpha).gamma;

    private static float Luminance(Color color)
    {
        var linear = color.linear;
        return 0.2126f * linear.r + 0.7152f * linear.g + 0.0722f * linear.b;
    }

    [Test]
    public void OnlyChangedOffersPulseAndOnlyVisibleProductsAreRead()
    {
        var notice = new ShopNotice();
        Assert.IsFalse(notice.Draw(3, true, false));
        Assert.IsTrue(notice.Badge);
        Assert.IsFalse(notice.Pulse);
        Assert.IsTrue(notice.Draw(3, true, true));
        Assert.IsFalse(notice.Badge);
        Assert.IsFalse(notice.Draw(3, true, true));
        Assert.IsFalse(notice.Draw(3, true, false));
        Assert.IsFalse(notice.Badge);
        Assert.IsFalse(notice.Draw(4, true, false));
        Assert.IsTrue(notice.Pulse);
        Assert.IsFalse(notice.Draw(4, true, false));
        Assert.IsFalse(notice.Pulse);
        Assert.IsTrue(notice.Badge);
        Assert.IsFalse(notice.Draw(5, false, false));
        Assert.IsFalse(notice.Badge);
    }

    [TestCase(false, false, true)]
    [TestCase(true, false, false)]
    [TestCase(false, true, false)]
    public void MiniSeparatesTooltipFromPriceAndMarksOnlyNewSlots(bool locked, bool sold, bool fresh)
    {
        var card = new ShopCard
        {
            Slot = new ShopSlotDto { IsLocked = locked, IsPurchased = sold, IsNewSlot = true },
            Relic = new RelicDto { Name = "시험 유물", Grade = "legendary", Price = 4, EffectText = "효과" },
            Candidates = sold ? System.Array.Empty<string>() : new[] { "S01" }
        };
        var offer = new ShopMiniOffer(card, new RelicGradeDto { Name = "전설" }, true);
        Assert.AreEqual(fresh, offer.Fresh);
        Assert.AreEqual(sold, offer.Purchased);
        Assert.AreEqual(locked, offer.Locked);
        Assert.AreEqual(!sold, offer.Candidate);
        Assert.AreEqual(!sold, offer.Legendary);
        Assert.AreEqual(sold ? "구매 완료" : "4 에테르", offer.Label);
        StringAssert.Contains("시험 유물", offer.Tooltip);
        StringAssert.Contains("전설", offer.Tooltip);
        Assert.AreEqual(!sold, offer.Tooltip.Contains("시너지 완성 가능"));
        StringAssert.DoesNotContain("S01", offer.Tooltip);
    }
}
