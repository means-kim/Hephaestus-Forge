using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public class GameSceneWiringTests
{
    // 그림·소리·재질이 아직 없거나, 그 자리에서는 쓰지 않아 비워 둔 참조. 채우면 여기에서 지운다.
    private static readonly Dictionary<string, string[]> OptionalFields = new()
    {
        ["StorageDragController"] = new[] { "_image" },
        ["EnhanceInfoView"] = new[] { "_comboFrame", "_laurel" },
        ["EnhanceResultEffectView"] = new[] { "_comboText", "_comboAura", "_forgePulse", "_platinumPulse", "_comboFragments", "_comboSmoke", "_laurelFade",
            "_hammerAudio", "_destruction", "_greatBackdrop", "_secondRing", "_pillar", "_shieldLight" },
        ["GameFeelView"] = new[] { "_hit", "_particles" },
        ["ShopEffectView"] = new[] { "_flip", "_goldRing" },
        ["ShopProductView"] = new[] { "_grayscale" },
        ["StorageSlotBarView"] = new[] { "_effects" },
        ["StorageSlotView"] = new[] { "_check" },
        ["CodexPageEffectsView"] = new[] { "_bookOverlay" },
        ["CodexPresentationView"] = new[] { "_gauge", "_wax", "_stamp", "_laurel", "_emblem", "_registration", "_category", "_complete" },
        ["SynergyBadgeView"] = new[] { "_details" },
        ["RelicSlotView"] = new[] { "_rightLink", "_previewLink", "_effects" },
        ["CurrencyNoticeView"] = new[] { "_etherTrail" },
        ["RelicEffectView"] = new[] { "_counter", "_accentMotion", "_burst._spark" },
        ["SynergyActivationEffectView"] = new[] { "_accents.Particles" },
        ["SynergyTriggerEffectView"] = new[] { "_motionLayer" },
        ["FinalChallengeView"] = new[] { "_challengeButton", "_chargeSound", "_cancelSound" },
        ["FinalImpactView"] = new[] { "_hud", "_circle", "_bolts" },
        ["BuffEffectView"] = new[] { "_styles.Acquire", "_styles.Consume", "_styles.End" },
        ["BuffDestructionView"] = new[] { "_ambient", "_activeBlade", "_smoke" },
        ["GameOverView"] = new[] { "_music", "_lava", "_hud", "_monochrome", "_ash", "_extinguish" },
        ["EndingView"] = new[] { "_creditsMusic" },
        ["EndingBirthView"] = new[] { "_birthSound", "_ring", "_whiteSword" },
        ["RunOpeningView"] = new[] { "_sparks", "_impact" },
        ["TitleView"] = new[] { "_emblem", "_book", "_seal", "_shine", "_backdrop", "_sparks", "_music", "_strike" },
        ["ForgeStageView"] = new[] { "_pattern", "_silhouettes", "_radialReveal", "_revealBackground" },
        ["ForgeMusicView"] = new[] { "_layers" },
    };

    private Scene _scene;
    private SerializedObject _installer;

    [OneTimeSetUp]
    public void OpenScene()
    {
        _scene = EditorSceneManager.OpenPreviewScene("Assets/00_Scenes/GameScene.unity");
        _installer = new SerializedObject(Find<GameInstaller>());
    }

    [OneTimeTearDown]
    public void CloseScene()
    {
        EditorSceneManager.ClosePreviewScene(_scene);
    }

    [TestCase(1174, true, false, "1,174 G (부족하면 무료)")]
    [TestCase(113889, true, false, "11.38만 G (부족하면 무료)")]
    [TestCase(113889, false, false, "11.38만 G")]
    [TestCase(0, false, true, "무료")]
    public void ForgeCostFitsAboveProbability(int cost, bool emergency, bool free, string expected)
    {
        var panel = Find<EnhanceInfoView>();
        var source = panel.transform.Find("CostText").GetComponent<TMPro.TextMeshProUGUI>();
        var probability = (RectTransform)panel.transform.Find("ProbabilityText");
        var area = source.rectTransform;
        Assert.Greater(area.anchoredPosition.y + area.rect.yMin, probability.anchoredPosition.y + probability.rect.yMax);
        Assert.LessOrEqual(area.anchoredPosition.y + area.rect.yMax, ((RectTransform)panel.transform).rect.yMax);
        Assert.AreEqual(1f, panel.GetComponent<UnityEngine.UI.Image>().color.a);
        var canvas = new GameObject("CostTest", typeof(Canvas));
        try
        {
            var label = Object.Instantiate(source, canvas.transform, false);
            label.text = EnhanceText.GetCost(new EnhancePreviewDto { Cost = cost, IsEmergencyFreeAvailable = emergency, IsFree = free });
            label.ForceMeshUpdate(true, true);
            Assert.AreEqual(expected, label.GetParsedText());
            Assert.AreEqual(1, label.textInfo.lineCount);
            Assert.IsFalse(label.isTextOverflowing);
            Assert.IsFalse(label.isTextTruncated);
            Assert.LessOrEqual(label.textBounds.size.x, area.rect.width);
            Assert.LessOrEqual(label.textBounds.size.y, area.rect.height);
            TestContext.WriteLine($"{expected} {label.fontSize}pt {label.textBounds.size}");
        }
        finally
        {
            Object.DestroyImmediate(canvas);
        }
    }

    [Test]
    public void SaleConfirmationCoversStoragePrices()
    {
        var panel = Find<SellConfirmPopup>().transform.Find("Panel").GetComponent<UnityEngine.UI.Image>();
        Assert.That(panel.enabled, Is.True);
        Assert.That(panel.color.a, Is.EqualTo(1f));
    }

    [TestCase("Shop", "Content", 264, "유료 강화 3회마다 무료 강화 1회")]
    [TestCase("Shop", "Content", 264, "미끄러짐·대실패 각각 25% 상대 감소, 감소분은 일반 실패로")]
    [TestCase("Shop", "Tooltip", 312, "실패 5회마다 성공 +1%p, 최대 +10%p")]
    [TestCase("AnalyticsConsent", "Body", 980, AnalyticsText.Body)]
    [TestCase("AnalyticsConsent", "Body", 980, AnalyticsText.Detail)]
    public void WrappedKoreanFitsPanel(string prefab, string field, int width, string text)
    {
        var source = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/02_Prefab/{(prefab == "Shop" ? "Shop" : "Analytics")}/{prefab}.prefab");
        var labels = source.GetComponentsInChildren<TMPro.TextMeshProUGUI>(true)
            .Where(t => t.name == field && t.rectTransform.sizeDelta.x == width)
            .OrderBy(t => t.rectTransform.sizeDelta.y);
        var original = text == AnalyticsText.Detail ? labels.Last() : labels.First();
        var canvas = new GameObject("Wrap", typeof(Canvas));
        try
        {
            var label = Object.Instantiate(original, canvas.transform, false);
            label.gameObject.SetActive(true);
            label.text = text;
            label.ForceMeshUpdate(true, true);
            var height = label.rectTransform.rect.height;
            TestContext.WriteLine($"{prefab}/{field}: {label.preferredHeight} / {height}");
            Assert.That(label.preferredHeight, Is.InRange(1f, height + 1f));
        }
        finally
        {
            Object.DestroyImmediate(canvas);
        }
    }

    [TestCase("Title", "Start", 1920)]
    [TestCase("Title", "Resume", 1920)]
    [TestCase("Title", "Start", 2560)]
    [TestCase("Title", "Resume", 2560)]
    [TestCase("PauseRun", "Resume", 1920)]
    public void MenuKeysReachAudioAndReturnInsideMenu(string prefab, string first, int width)
    {
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/02_Prefab/GameFlow/{prefab}.prefab");
        var root = (GameObject)PrefabUtility.InstantiatePrefab(asset, _scene);
        // 타이틀 메뉴는 화면 가장자리에 맞춰 놓이므로 실제 화면 크기의 Canvas가 있어야 위아래가 맞는다.
        var canvas = new GameObject("MenuCanvas", typeof(Canvas));
        SceneManager.MoveGameObjectToScene(canvas, _scene);
        canvas.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
        // GameScene의 CanvasScaler는 너비와 높이를 같은 비중으로 반영한다.
        float scale = Mathf.Sqrt(width / 1920f);
        ((RectTransform)canvas.transform).sizeDelta = new Vector2(width, 1080f) / scale;
        if (prefab == "Title")
        {
            root.transform.SetParent(canvas.transform, false);
        }
        try
        {
            root.SetActive(true);
            var audio = root.GetComponentInChildren<AudioToggleView>(true);
            Transform menu = audio.transform.parent;
            for (var node = menu; node != null; node = node.parent)
            {
                node.gameObject.SetActive(true);
            }
            if (prefab == "Title")
            {
                var group = menu.GetComponent<CanvasGroup>();
                group.blocksRaycasts = true;
                root.GetComponentInChildren<TitleView>(true).Show(first == "Resume", false);
            }
            else
            {
                foreach (var item in menu.GetComponentsInChildren<UnityEngine.UI.Button>(true))
                {
                    item.gameObject.SetActive(item.name == "Resume" || item.name == "Save");
                }
            }
            audio.Initialize(new AudioPreferenceUseCase(new AudioPreferenceManager(new AudioPreferenceRepository())));
            var entry = menu.GetComponentsInChildren<UnityEngine.UI.Button>().Single(item => item.name == first);
            var next = prefab == "Title" ? entry.FindSelectableOnUp() : entry.FindSelectableOnDown();
            foreach (string name in new[] { "Music", "Effects", "Ambience" })
            {
                Assert.That(next, Is.EqualTo(audio.transform.Find(name).GetComponent<UnityEngine.UI.Toggle>()));
                Assert.That(next.IsInteractable(), Is.True);
                next.GetComponent<AudioToggleNavigation>().OnSelect(null);
                var back = prefab == "Title" ? next.FindSelectableOnDown() : next.FindSelectableOnUp();
                Assert.That(back, Is.InstanceOf<UnityEngine.UI.Button>());
                Assert.That(back.transform.IsChildOf(menu), Is.True);
                if (prefab == "Title")
                {
                    Assert.That(back, Is.EqualTo(entry), name);
                }
                next = next.FindSelectableOnRight();
            }
            Assert.That(next, Is.Null);
        }
        finally
        {
            Object.DestroyImmediate(root);
            Object.DestroyImmediate(canvas);
        }
    }

    [Test]
    public void FinalStrikeUsesForgePartsAndNewEquipmentHasLandingSound()
    {
        var stage = Find<ForgeStageView>().transform;
        var impact = new SerializedObject(Find<FinalImpactView>());
        Assert.That(impact.FindProperty("_hammer").objectReferenceValue, Is.EqualTo(stage.Find("Hammer")));
        Assert.That(impact.FindProperty("_anvil").objectReferenceValue, Is.EqualTo(stage.Find("Anvil")));
        var effect = new SerializedObject(Find<NewEquipmentEffectView>());
        var sound = (AudioSource)effect.FindProperty("_landSound").objectReferenceValue;
        Assert.That(sound.playOnAwake, Is.False);
        Assert.That(sound.clip.name, Is.EqualTo("SE01_L2_Anvil"));
    }

    [TestCase("_sellHelp", "HelpT02")]
    [TestCase("_storageHelp", "HelpT05")]
    [TestCase("_shopHelp", "HelpT07")]
    [TestCase("_relicHelp", "HelpT08")]
    [TestCase("_buffHelp", "HelpT12")]
    [TestCase("_codexHelp", "HelpT13")]
    public void 도움말_버튼은_각_시스템의_활성_대상을_참조한다(string field, string name)
    {
        var installer = new SerializedObject(Find<GameInstaller>());
        var button = (UnityEngine.UI.Button)installer.FindProperty(field).objectReferenceValue;
        Assert.That(button.name, Is.EqualTo(name));
        Assert.That(button.gameObject.activeSelf, Is.True);
        Assert.That(button.targetGraphic.raycastTarget, Is.True);
    }

    [Test]
    public void 유물_다섯_칸의_용암_궤적은_대장간의_같은_지점에서_출발한다()
    {
        var origin = FindAll<RectTransform>().Single(item => item.name == "LavaOrigin");
        Assert.That(origin.IsChildOf(Find<ForgeStageView>().transform), Is.True);
        var slots = FindAll<RelicEffectView>().ToArray();
        var bar = Find<RelicBarView>();
        Assert.That(bar.GetComponentsInChildren<RelicEffectView>(true), Is.EquivalentTo(slots));
        Assert.That(bar.GetComponentsInChildren<SynergyActivationEffectView>(true), Has.Length.EqualTo(1));
        Assert.That(slots, Has.Length.EqualTo(5));
        foreach (var slot in slots)
        {
            Assert.That(new SerializedObject(slot).FindProperty("_lava").objectReferenceValue, Is.EqualTo(origin));
        }
    }

    [Test]
    public void 타이틀과_재도전은_같은_시작_연출을_사용한다()
    {
        var opening = Find<RunOpeningView>();
        var result = new SerializedObject(Find<RunResultBinder>());
        Assert.That(_installer.FindProperty("_runOpeningView").objectReferenceValue, Is.EqualTo(opening));
        Assert.That(result.FindProperty("_opening").objectReferenceValue, Is.EqualTo(opening));
        Assert.That(opening.gameObject.activeInHierarchy, Is.True);
        Assert.That(new SerializedObject(opening).FindProperty("_panels").arraySize, Is.EqualTo(3));
    }

    [Test]
    public void 배치한_화면은_모두_설치_스크립트에_연결되어_있다()
    {
        Assert.That(EmptyFields(_installer), Is.Empty);
    }

    [Test]
    public void 저장_안내는_타이틀과_독립적으로_열리고_통신_실패_안내를_가리지_않는다()
    {
        var view = Find<SaveScreenView>();
        var screen = new SerializedObject(view);
        var dialog = (GameObject)screen.FindProperty("_dialog").objectReferenceValue;
        var reset = (UnityEngine.UI.Button)screen.FindProperty("_reset").objectReferenceValue;
        var progress = (UnityEngine.UI.Image)screen.FindProperty("_progress").objectReferenceValue;
        var background = (CanvasGroup)_installer.FindProperty("_saveBackground").objectReferenceValue;
        Assert.That(view.gameObject.activeInHierarchy, Is.True);
        Assert.That(dialog.activeSelf, Is.False);
        Assert.That(dialog.transform.IsChildOf(background.transform), Is.False);
        Assert.That(reset.transform.IsChildOf(Find<TitleView>().transform), Is.True);
        Assert.That(reset.transform.IsChildOf(background.transform), Is.True);
        Assert.That(Find<SaveResetHoldView>().transform.IsChildOf(dialog.transform), Is.True);
        Assert.That(progress.type, Is.EqualTo(UnityEngine.UI.Image.Type.Filled));
        Assert.That(progress.sprite != null, Is.True);
        Assert.That(Order("SaveDialog"), Is.GreaterThan(Order("Overlay")).And.LessThan(Order("RequestStatusView")));
    }

    [Test]
    public void 씬의_게임_컴포넌트에는_모르는_빈_참조가_없다()
    {
        var missing = new List<string>();
        foreach (MonoBehaviour component in FindAll<MonoBehaviour>().Where(IsGameComponent))
        {
            string type = component.GetType().Name;
            string[] optional = OptionalFields.TryGetValue(type, out string[] fields) ? fields : new string[0];
            missing.AddRange(EmptyFields(new SerializedObject(component)).Except(optional)
                .Select(field => $"{component.name} {type}.{field}"));
        }

        Assert.That(string.Join("\n", missing), Is.Empty);
    }

    [Test]
    public void 씬에_스크립트가_사라진_컴포넌트가_없다()
    {
        IEnumerable<string> broken = FindAll<Transform>()
            .Where(target => GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(target.gameObject) > 0)
            .Select(target => target.name);
        Assert.That(broken, Is.Empty);
    }

    // 버프 파괴 연출이 흔드는 객체를 함께 쓰면 겹칠 때 원래 자리로 돌아오지 않는다.
    [Test]
    public void 공통_연출의_틀은_버프_흔들림과_겹치지_않고_장비가_따라간다()
    {
        var frame = (RectTransform)new SerializedObject(Find<GameFeelView>()).FindProperty("_frame").objectReferenceValue;
        var flash = (CanvasGroup)new SerializedObject(Find<GameFeelView>()).FindProperty("_flash").objectReferenceValue;
        Assert.That(flash.transform.parent, Is.EqualTo(frame));
        Assert.That(flash.transform.GetSiblingIndex(), Is.GreaterThan(0));
        Assert.That(flash.alpha, Is.Zero);
        Assert.That(flash.blocksRaycasts, Is.False);
        var image = flash.GetComponent<UnityEngine.UI.Image>();
        Assert.That(image.raycastTarget, Is.False);
        Assert.That(image.color.a, Is.GreaterThan(0f).And.LessThan(1f));
        var shake = new SerializedObject(Find<BuffEffectView>()).FindProperty("_shakeWrapper").objectReferenceValue;
        Assert.That(shake, Is.Not.EqualTo(frame));
        Assert.That(Find<ForgeStageView>().transform.IsChildOf(frame), Is.True);
        var follow = Find<EquipmentView>().GetComponent<GameFeelFollowView>();
        Assert.That(new SerializedObject(follow).FindProperty("_frame").objectReferenceValue, Is.EqualTo(frame));
    }

    [Test]
    public void 전체_화면은_팝업보다_앞에_그린다()
    {
        int overlay = Order("Overlay");
        int currency = Order("CurrencyHud");
        Assert.That(currency, Is.GreaterThan(0).And.LessThan(Order("Popup")).And.LessThan(Order("Detail")));
        int swap = Order("Swap");
        Assert.That(swap, Is.GreaterThan(Order("Detail")).And.GreaterThan(Order("Full")).And.LessThan(5));
        Assert.That(Order("Book"), Is.GreaterThan(swap).And.GreaterThan(Order("Popup")).And.LessThan(5));
        Assert.That(new[] { Order("Popup"), Order("Detail"), Order("Full"), Order("Swap"), Order("Book") }, Is.All.LessThan(overlay));
        Assert.That(Order("RequestStatusView"), Is.GreaterThan(overlay));
    }

    // 책이 꺼져 있어도 캔버스의 순서를 읽어 그 앞에 놓아야 한다.
    [Test]
    public void 도감의_책_펼침은_책보다_앞에_그린다()
    {
        var codex = Find<CodexView>();
        var book = (GameObject)new SerializedObject(codex).FindProperty("_book").objectReferenceValue;
        bool wasActive = book.activeSelf;
        book.SetActive(false);
        typeof(CodexView).GetMethod("BindArt", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(codex, null);
        Transform motion = codex.transform.Find("SS17");
        try
        {
            Assert.That(motion.TryGetComponent(out Canvas canvas), Is.True);
            Assert.That(canvas.overrideSorting, Is.True);
            Assert.That(canvas.sortingOrder, Is.GreaterThan(Order("Book")));
            Assert.That(canvas.sortingOrder, Is.LessThan(Order("Presentation")));
        }
        finally
        {
            Object.DestroyImmediate(motion.gameObject);
            book.SetActive(wasActive);
        }
    }

    [Test]
    public void 보관함과_활성_장비는_같은_판매_확인창을_쓴다()
    {
        var storage = new SerializedObject(Find<StorageSlotBarView>());
        Assert.That(storage.FindProperty("_salePopup").objectReferenceValue, Is.EqualTo(Find<SellConfirmPopup>()));
    }

    [Test]
    public void 응답_대기_중_장비를_누르면_응답_뒤에도_클릭으로_처리하지_않는다()
    {
        var view = Find<EquipmentClickView>();
        bool ready = false;
        view.Initialize(null, null, () => ready);
        var press = new UnityEngine.EventSystems.PointerEventData(null) { eligibleForClick = true };
        view.OnPointerDown(press);
        ready = true;
        Assert.That(press.eligibleForClick, Is.False);

        var next = new UnityEngine.EventSystems.PointerEventData(null) { eligibleForClick = true };
        view.OnPointerDown(next);
        Assert.That(next.eligibleForClick, Is.True);
    }

    [Test]
    public void 강화_입력은_버프_연출과_연결되어_있다()
    {
        var input = new SerializedObject(Find<EnhanceInputView>());
        Assert.That(input.FindProperty("_buffEffect").objectReferenceValue, Is.EqualTo(Find<BuffEffectView>()));
    }

    [Test]
    public void 공통_타격음은_최종_도전의_SE29만_맡는다()
    {
        var audio = new SerializedObject(Find<GameFeelAudioView>());
        var source = (AudioSource)audio.FindProperty("_source").objectReferenceValue;
        Assert.That(source.playOnAwake, Is.False);
        Assert.That(source.loop, Is.False);
        var sounds = audio.FindProperty("_sounds");
        Assert.That(sounds.arraySize, Is.EqualTo(1));
        var cue = sounds.GetArrayElementAtIndex(0);
        Assert.That(cue.FindPropertyRelative("Key").stringValue, Is.EqualTo("SE29"));
        Assert.That(cue.FindPropertyRelative("Clip").objectReferenceValue.name, Is.EqualTo("SE29_FinalHit"));
    }

    [Test]
    public void 판매_연출은_금화_소리를_낸다()
    {
        var sale = new SerializedObject(Find<SellEffectView>());
        var slots = sale.FindProperty("_storageHighlights");
        Assert.That(slots.arraySize, Is.EqualTo(5));
        for (int i = 0; i < slots.arraySize; i++)
        {
            var slot = (RectTransform)slots.GetArrayElementAtIndex(i).objectReferenceValue;
            Assert.That(slot.parent.name, Is.EqualTo("Slot" + i));
            Assert.That(slot.gameObject.activeSelf, Is.False);
            Assert.That(slot.GetComponent<UnityEngine.UI.Image>().raycastTarget, Is.False);
        }
        var gem = (RectTransform)sale.FindProperty("_ether").GetArrayElementAtIndex(0).objectReferenceValue;
        Assert.That(gem.GetComponent<UnityEngine.UI.Image>().sprite, Is.Not.Null);
        var sound = (AudioSource)sale.FindProperty("_sound").objectReferenceValue;
        Assert.That(sound.clip != null, Is.True);
        Assert.That(sound.clip.name, Is.EqualTo("SE16_Gold"));
        Assert.That(sound.playOnAwake, Is.False);
    }

    [Test]
    public void 설정_버튼은_설정_창과_열림_소리를_함께_부른다()
    {
        var button = FindAll<UnityEngine.UI.Button>().Single(item => item.name == "AnalyticsSettingsButton");
        Assert.That(_installer.FindProperty("_analyticsSettings").objectReferenceValue, Is.EqualTo(button));
        var label = button.GetComponentInChildren<TMPro.TMP_Text>(true);
        Assert.That(label.text, Is.EqualTo(AnalyticsText.GetSettingsLabel(AnalyticsParticipation.Pending)));
        var click = button.onClick;
        var calls = Enumerable.Range(0, click.GetPersistentEventCount())
            .Select(index => (click.GetPersistentTarget(index)?.GetType(), click.GetPersistentMethodName(index))).ToArray();
        Assert.That(calls, Does.Contain((typeof(AnalyticsBinder), nameof(AnalyticsBinder.OpenSettings))));
        Assert.That(calls, Does.Contain((typeof(PauseRunBinder), nameof(PauseRunBinder.PlaySettingsOpened))));
    }

    [Test]
    public void 상점은_음악_전체의_음량을_줄인다()
    {
        var music = new SerializedObject(Find<ShopPopupView>()).FindProperty("_music");
        Assert.That(music.objectReferenceValue, Is.EqualTo(Find<ForgeMusicView>()));
    }

    [TestCase("EQ-001")]
    [TestCase("EQ-020")]
    [TestCase("EQ-021")]
    [TestCase("R20")]
    [TestCase("S06")]
    [TestCase("B08")]
    public void 콘텐츠_ID로_아이콘을_찾는다(string contentId)
    {
        var icons = (ContentIcons)typeof(GameInstaller)
            .GetField("_contentIcons", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            .GetValue(_installer.targetObject);
        var icon = icons.GetContent(contentId);
        Assert.That(icon != null, Is.True);
        if (contentId == "EQ-021")
        {
            Assert.That(icon, Is.EqualTo(icons.GetContent("EQ-001")));
        }
    }

    // 설치 스크립트는 위의 시험이 따로 본다.
    private static bool IsGameComponent(MonoBehaviour component)
    {
        return component is not (null or GameInstaller) && component.GetType().Assembly == typeof(GameInstaller).Assembly;
    }

    // 배열 번호를 뺀 이름으로 모은다. m_으로 시작하는 Unity 기본 필드는 보지 않는다.
    private static IEnumerable<string> EmptyFields(SerializedObject target)
    {
        var fields = new HashSet<string>();
        SerializedProperty property = target.GetIterator();
        while (property.NextVisible(true))
        {
            bool isEmpty = property.propertyType == SerializedPropertyType.ObjectReference && property.objectReferenceValue == null;
            if (isEmpty && !property.propertyPath.StartsWith("m_"))
            {
                fields.Add(Regex.Replace(property.propertyPath, @"\.Array\.data\[\d+\]", string.Empty));
            }
        }

        return fields;
    }

    private int Order(string canvasName)
    {
        return FindAll<Canvas>().Single(canvas => canvas.name == canvasName).sortingOrder;
    }

    private T Find<T>() where T : Component
    {
        return FindAll<T>().Single();
    }

    private IEnumerable<T> FindAll<T>() where T : Component
    {
        return _scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<T>(true));
    }
}
