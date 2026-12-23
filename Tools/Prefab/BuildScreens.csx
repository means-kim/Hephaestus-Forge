// Editor 전용. Tools/Prefab/README.md의 프로젝트·브랜치 확인 후에만 실행한다.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

{
    const string rootPath = "Assets/02_Prefab/";
    const string inputPath = "Assets/Settings/InputSystem_Actions.inputactions";
    var notes = new HashSet<string>();
    var sprites = new Dictionary<string, Sprite>();
    var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/06_Font/Galmuri11 SDF.asset");
    if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
    {
        throw new InvalidOperationException("플레이와 컴파일을 먼저 끝내세요.");
    }
    if (font == null || !AssetDatabase.IsValidFolder("Assets/02_Prefab"))
    {
        throw new InvalidOperationException("프로젝트와 Galmuri11 SDF 임포트 상태를 확인하세요.");
    }

    var actions = AssetDatabase.LoadAllAssetsAtPath(inputPath).OfType<InputActionReference>().ToArray();
    InputActionReference Key(string name)
    {
        var key = actions.FirstOrDefault(a => a != null && a.action != null &&
            (a.action.actionMap.name + "/" + a.action.name == name || a.action.name == name));
        if (key == null)
        {
            notes.Add("입력 액션 연결 필요 — " + name);
        }
        return key;
    }

    Sprite Art(string name)
    {
        if (sprites.TryGetValue(name, out var cached))
        {
            return cached;
        }
        var path = AssetDatabase.FindAssets(name + " t:Sprite", new[] { "Assets/03_Sprite" })
            .Select(AssetDatabase.GUIDToAssetPath)
            .Single(p => Path.GetFileNameWithoutExtension(p) == name);
        var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (sprite == null)
        {
            throw new InvalidOperationException("Sprite 임포트 확인 — " + path);
        }
        sprites.Add(name, sprite);
        return sprite;
    }

    // 인스펙터에 보이는 실제 필드만 연결한다. 잘못된 이름이나 타입이면 저장 전에 중단한다.
    void Wire(Component owner, params (string field, object value)[] bindings)
    {
        using var so = new SerializedObject(owner);
        foreach (var (field, value) in bindings)
        {
            var p = so.FindProperty(field);
            if (p == null)
            {
                throw new MissingFieldException(owner.GetType().Name, field);
            }
            if (value is Array items)
            {
                p.arraySize = items.Length;
                for (int i = 0; i < items.Length; i++)
                {
                    var element = p.GetArrayElementAtIndex(i);
                    element.objectReferenceValue = (UnityEngine.Object)items.GetValue(i);
                }
            }
            else if (value is int number)
            {
                p.intValue = number;
            }
            else
            {
                p.objectReferenceValue = (UnityEngine.Object)value;
            }
        }
        so.ApplyModifiedPropertiesWithoutUndo();
        so.Update();
        foreach (var (field, value) in bindings)
        {
            var p = so.FindProperty(field);
            if (value is Array array)
            {
                for (int i = 0; i < array.Length; i++)
                {
                    if (p.GetArrayElementAtIndex(i).objectReferenceValue != (UnityEngine.Object)array.GetValue(i))
                    {
                        throw new InvalidOperationException(owner.name + "." + field + "[" + i + "]");
                    }
                }
            }
            else if (value is UnityEngine.Object expected && p.objectReferenceValue != expected)
            {
                throw new InvalidOperationException(owner.name + "." + field);
            }
        }
    }

    GameObject Node(GameObject parent, string name, float x, float y, float w, float h)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = LayerMask.NameToLayer("UI");
        var rect = (RectTransform)go.transform;
        if (parent != null)
        {
            rect.SetParent(parent.transform, false);
        }
        rect.sizeDelta = new Vector2(w, h);
        rect.anchoredPosition = new Vector2(x, y);
        return go;
    }

    void Stretch(GameObject go)
    {
        var rect = (RectTransform)go.transform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    Image Pic(GameObject parent, string name, string art, float x, float y, float w, float h)
    {
        var image = Node(parent, name, x, y, w, h).AddComponent<Image>();
        image.raycastTarget = false;
        if (art != null)
        {
            image.sprite = Art(art);
            image.type = image.sprite.border == Vector4.zero ? Image.Type.Simple : Image.Type.Sliced;
        }
        else
        {
            image.enabled = false;
        }
        return image;
    }

    GameObject Shade(GameObject parent, string name)
    {
        var go = Node(parent, name, 0, 0, 0, 0);
        Stretch(go);
        go.AddComponent<Image>().color = new Color(0.035f, 0.022f, 0.065f, 0.78f);
        return go;
    }

    GameObject Dialog(GameObject parent, string name, float w, float h, string art = "UI02_Dialog")
    {
        var shade = Shade(parent, name);
        shade.SetActive(false);
        return Pic(shade, "Surface", art, 0, 0, w, h).gameObject;
    }

    TextMeshProUGUI Label(GameObject parent, string name, string content, float x, float y,
        float w, float h, int size = 25)
    {
        var t = Node(parent, name, x, y, w, h).AddComponent<TextMeshProUGUI>();
        t.font = font;
        t.text = content;
        t.color = new Color32(255, 237, 190, 255);
        t.alignment = TextAlignmentOptions.Center;
        t.fontSize = t.fontSizeMax = size;
        t.fontSizeMin = Math.Min(15, size);
        t.enableAutoSizing = true;
        t.raycastTarget = false;
        return t;
    }

    Button Btn(GameObject parent, string name, string text, float x, float y, float w = 190,
        float h = 60, string art = "UI05_Default", bool retry = false)
    {
        var img = Pic(parent, name, art, x, y, w, h);
        img.raycastTarget = true;
        Button btn = retry ? img.gameObject.AddComponent<RetryButton>() : img.gameObject.AddComponent<Button>();
        btn.targetGraphic = img;
        btn.navigation = new Navigation { mode = Navigation.Mode.None };
        if (text != null)
        {
            Label(img.gameObject, "Label", text, 0, 0, w - 18, h - 10, 23);
        }
        return btn;
    }

    GameObject Icon(GameObject p, string art, float x, float y, float size)
    {
        var img = Pic(p, art, art, x, y, size, size);
        img.preserveAspect = true;
        return img.gameObject;
    }

    AudioSource Sound(GameObject p, string name)
    {
        var source = Node(p, name, 0, 0, 1, 1).AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0;
        return source;
    }

    ParticleSystem Particles(GameObject p, string name, bool loop)
    {
        var ps = Node(p, name, 0, 0, 1, 1).AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.playOnAwake = false;
        main.useUnscaledTime = true;
        main.loop = loop;
        main.startLifetime = 0.5f;
        main.startSize = 6;
        main.startSpeed = 90;
        main.startColor = (Color)new Color32(255, 189, 79, 255);
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        var emission = ps.emission;
        emission.rateOverTime = loop ? 14 : 0;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0, (short)18) });
        return ps;
    }

    // 긴 설명은 버튼 위로 넘치지 않도록 별도 스크롤 영역에 둔다.
    TMP_Text Scroll(GameObject p, string name, float x, float y, float w, float h)
    {
        var box = Node(p, name, x, y, w, h);
        box.AddComponent<Image>().color = new Color(0.07f, 0.04f, 0.09f, 0.88f);
        var viewport = Node(box, "Viewport", 0, 0, w - 24, h - 16);
        viewport.AddComponent<RectMask2D>();
        var text = Label(viewport, "Content", "", 0, 0, w - 24, h - 16, 21);
        text.enableAutoSizing = false;
        text.alignment = TextAlignmentOptions.TopLeft;
        var content = text.rectTransform;
        content.anchorMin = content.anchorMax = content.pivot = new Vector2(0.5f, 1);
        content.anchoredPosition = Vector2.zero;
        text.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        var scroll = box.AddComponent<ScrollRect>();
        scroll.horizontal = false;
        scroll.viewport = (RectTransform)viewport.transform;
        scroll.content = content;
        scroll.scrollSensitivity = 32;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        return text;
    }

    Animator Animate(GameObject p, string file, bool triggers, params string[] states)
    {
        string path = rootPath + file + ".controller";
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
        if (controller == null)
        {
            if (File.Exists(path))
            {
                throw new IOException(path);
            }
            controller = AnimatorController.CreateAnimatorControllerAtPath(path);
            var machine = controller.layers[0].stateMachine;
            var idle = machine.AddState("Idle");
            machine.defaultState = idle;
            for (int i = 0; i < states.Length; i++)
            {
                var state = machine.AddState(states[i]);
                var clip = new AnimationClip { name = states[i] };
                AssetDatabase.AddObjectToAsset(clip, controller);
                var curve = new AnimationCurve(new Keyframe(0, 1), new Keyframe(0.10f, 1.04f + i * 0.015f),
                    new Keyframe(0.28f, 1));
                foreach (string axis in new[] { "x", "y" })
                {
                    AnimationUtility.SetEditorCurve(clip,
                        EditorCurveBinding.FloatCurve("", typeof(Transform), "m_LocalScale." + axis), curve);
                }
                state.motion = clip;
                if (triggers)
                {
                    controller.AddParameter(states[i], AnimatorControllerParameterType.Trigger);
                    var enter = machine.AddAnyStateTransition(state);
                    enter.hasExitTime = false;
                    enter.duration = 0;
                    enter.AddCondition(AnimatorConditionMode.If, 0, states[i]);
                }
                var exit = state.AddTransition(idle);
                exit.hasExitTime = true;
                exit.exitTime = 1;
                exit.duration = 0;
            }
            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssetIfDirty(controller);
        }
        var animator = p.AddComponent<Animator>();
        animator.runtimeAnimatorController = controller;
        animator.updateMode = AnimatorUpdateMode.UnscaledTime;
        return animator;
    }

    ShopProductView Product(GameObject p, float y, float size)
    {
        var holder = Node(p, "Product", 0, y, size, size);
        var product = holder.AddComponent<ShopProductView>();
        var glow = Icon(holder, "FX10_Aura", 0, 0, size * 1.25f);
        var border = Pic(holder, "Border", "UI14_Relic_1", 0, 0, size, size);
        var icon = Pic(holder, "Relic", null, 0, 0, size * 0.72f, size * 0.72f);
        icon.preserveAspect = true;
        Wire(product, ("_icon", icon), ("_border", border), ("_legendaryGlow", glow),
            ("_soldStamp", Label(holder, "Sold", "판매 완료", 0, 0, size, 40, 20).gameObject),
            ("_lockDecoration", Icon(holder, "IC11_Lock", size * 0.35f, size * 0.35f, 36)));
        return product;
    }

    void Shop(GameObject root)
    {
        var popup = root.AddComponent<ShopPopupView>();
        var mini = new ShopMiniView[3];
        var cards = new ShopCardView[3];
        var bar = Node(root, "Offers", 0, 425, 510, 162);
        var badge = Label(bar, "New", "NEW", -263, 0, 74, 40);
        var body = Dialog(root, "Popup", 1190, 868, "UI01_Panel");
        Pic(body, "Altar", "PN04_Altar", 0, 26, 1100, 620);
        Label(body, "Heading", "신들의 상점", 0, 375, 500, 60, 38);
        UnityEventTools.AddPersistentListener(Btn(body, "Close", null, 520, 372, 52, 52, "IC08_Close").onClick, popup.Close);
        var row = Node(body, "Cards", 0, 24, 1080, 570);
        for (int i = 0; i < 3; i++)
        {
            var card = Pic(row, "Card" + i, "PN05_Card", (i - 1) * 350, 0, 332, 566).gameObject;
            var full = Product(card, 155, 152);
            cards[i] = card.AddComponent<ShopCardView>();
            var purchase = Btn(card, "Buy", "구매", 0, -161, 268, 56, "UI08_Confirm");
            var toggle = Btn(card, "Lock", "잠금", 0, -226, 220, 50);
            Wire(cards[i], ("_purchase", purchase), ("_toggle", toggle),
                ("_purchaseLabel", purchase.GetComponentInChildren<TMP_Text>(true)),
                ("_lockLabel", toggle.GetComponentInChildren<TMP_Text>(true)),
                ("_description", Scroll(card, "Description", 0, -27, 288, 182)),
                ("_synergyGlow", Icon(card, "FX03_Ring", 0, 155, 174)),
                ("_synergyIcon", Icon(card, "PN03_Bond", -112, 204, 48)));

            var b = Btn(bar, "Mini" + i, null, (i - 1) * 156, 0, 148, 156, "UI04_Plate");
            var m = b.gameObject;
            mini[i] = m.AddComponent<ShopMiniView>();
            var tip = Label(m, "Tooltip", "", 0, -153, 355, 140, 19);
            tip.gameObject.SetActive(false);
            Wire(mini[i], ("_button", b), ("_mini", Product(m, 16, 86)), ("_full", full),
                ("_price", Label(m, "Price", "", 12, -51, 110, 32, 19)),
                ("_candidate", Icon(m, "PN03_Bond", -48, 49, 32)),
                ("_fresh", Label(m, "Fresh", "NEW", 44, 52, 52, 24, 16).gameObject),
                ("_tooltip", tip), ("_pulse", Animate(m, "Shop/Mini", true, "AutoRefresh")));
            Icon(m, "CO02_Ether", -52, -51, 24);
        }

        var replaceBody = Dialog(body.transform.parent.gameObject, "Replace", 920, 644);
        var replace = replaceBody.transform.parent.gameObject.AddComponent<ShopReplaceView>();
        var choices = new Button[5];
        for (int i = 0; i < choices.Length; i++)
        {
            choices[i] = Btn(replaceBody, "Slot" + i, "유물 " + (i + 1), (i - 2) * 158, 204, 144, 90);
        }
        Wire(replace, ("_slots", choices), ("_detail", Scroll(replaceBody, "Comparison", 0, 0, 796, 270)),
            ("_confirm", Btn(replaceBody, "Confirm", "교체 구매", -118, -222)));
        UnityEventTools.AddPersistentListener(Btn(replaceBody, "Cancel", "취소", 118, -222).onClick, popup.Close);
        var warn = Dialog(body.transform.parent.gameObject, "Warning", 800, 440);
        var effects = root.AddComponent<ShopEffectView>();
        Wire(effects, ("_animator", Animate(row, "Shop/Offers", true,
            "Refresh", "Legendary", "TripleLegendary", "Purchased")));
        Wire(popup, ("_popup", body.transform.parent.gameObject), ("_newBadge", badge.gameObject),
            ("_cards", cards), ("_replace", replace), ("_effects", effects), ("_cancel", Key("UI/Cancel")),
            ("_probability", Label(body, "Odds", "", 0, 326, 970, 34, 20)),
            ("_error", Label(body, "Error", "", 0, -284, 980, 40, 21)),
            ("_cost", Label(body, "Cost", "", -150, -353, 350, 52)),
            ("_refresh", Btn(body, "Refresh", "갱신", 132, -353, 226)),
            ("_warning", warn.transform.parent.gameObject),
            ("_warningMessage", Label(warn, "Message", "", 0, 50, 680, 208)),
            ("_proceed", Btn(warn, "Proceed", "계속", -115, -119)),
            ("_back", Btn(warn, "Back", "돌아가기", 115, -119)));
        Icon(body, "IC13_Refresh", 58, -353, 32);
        Wire(root.AddComponent<ShopBinder>(), ("_popup", popup), ("_slots", mini));
        notes.Add("상점 — 씬의 _music과 상품 6개의 _grayscale 재질 연결");
    }

    void Storage(GameObject root)
    {
        var bar = root.AddComponent<StorageSlotBarView>();
        StorageSlotView[] Slots(GameObject parent, float y, bool drag)
        {
            var slots = new StorageSlotView[5];
            for (int i = 0; i < slots.Length; i++)
            {
                var btn = Btn(parent, "Slot" + i, null, (i - 2) * 166, y, 158, 158, "UI13_Equip");
                var cell = btn.gameObject;
                var icon = Pic(cell, "Item", null, 0, 19, 98, 98);
                icon.preserveAspect = true;
                slots[i] = cell.AddComponent<StorageSlotView>();
                Wire(slots[i], ("_button", btn), ("_icon", icon), ("_frame", cell.GetComponent<Image>()),
                    ("_label", Label(cell, "Description", "", 0, -47, 144, 46, 18)),
                    ("_highlight", Icon(cell, "UI18_Selected", 0, 0, 158)));
                if (drag)
                {
                    Wire(cell.AddComponent<StorageDragController>(), ("_bar", bar), ("_slot", i),
                        ("_point", (int)DragPoint.StorageSlot), ("_image", icon.gameObject.AddComponent<CanvasGroup>()));
                }
            }
            return slots;
        }

        var rack = Pic(root, "Rack", "PN01_Rack", 0, -408, 1200, 196).gameObject;
        var detail = Dialog(root, "Detail", 1060, 792);
        var detailView = detail.transform.parent.gameObject.AddComponent<StorageDetailPopup>();
        Wire(detailView, ("_slots", Slots(detail, 239, false)),
            ("_description", Scroll(detail, "Details", 0, -32, 928, 342)),
            ("_selectAll", Btn(detail, "SelectAll", "전체 선택", -342, -284)),
            ("_sell", Btn(detail, "Sell", "판매", -114, -284)),
            ("_swap", Btn(detail, "Swap", "교체", 114, -284)),
            ("_close", Btn(detail, "Close", "닫기", 342, -284)));
        var full = Dialog(root, "Full", 1060, 744);
        var fullView = full.transform.parent.gameObject.AddComponent<StorageFullPopup>();
        Label(full, "Heading", "보관함이 가득 찼습니다", 0, 302, 836, 48, 32);
        Wire(fullView, ("_slots", Slots(full, 168, false)),
            ("_description", Scroll(full, "Preview", 0, -65, 898, 248)),
            ("_swap", Btn(full, "Swap", "교체", -239, -262)),
            ("_sellAndStore", Btn(full, "SellAndStore", "판매 후 보관", 0, -262, 230)),
            ("_cancel", Btn(full, "Cancel", "취소", 239, -262)));

        var swap = Dialog(root, "Swap", 860, 580);
        var swapView = swap.transform.parent.gameObject.AddComponent<StorageSwapConfirmPopup>();
        Icon(swap, "IC19_Swap", 0, 151, 54);
        Wire(swapView, ("_active", Pic(swap, "Active", "E01_RustSword", -144, 151, 134, 134)),
            ("_target", Pic(swap, "Target", "E01_RustSword", 144, 151, 134, 134)),
            ("_description", Label(swap, "Comparison", "", 0, -38, 734, 186)),
            ("_accept", Btn(swap, "Accept", "교체", -112, -194)),
            ("_cancel", Btn(swap, "Cancel", "취소", 112, -194)));
        var sale = Dialog(root, "Sale", 920, 720);
        var confirm = sale.transform.parent.gameObject.AddComponent<SellConfirmPopup>();
        Wire(confirm, ("_equipmentText", Scroll(sale, "Equipment", 0, 194, 780, 188)),
            ("_rewardText", Label(sale, "Reward", "", 0, 48, 762, 94)),
            ("_lostEffectText", Label(sale, "Lost", "", 0, -62, 762, 116)),
            ("_questionText", Label(sale, "Question", "", 0, -168, 762, 82)),
            ("_sellButton", Btn(sale, "Sell", "판매", -125, -261, 208, 64, "UI07_Sale")),
            ("_cancelButton", Btn(sale, "Cancel", "취소", 125, -261)));
        Wire(bar, ("_slots", Slots(rack, 0, true)), ("_detail", detailView), ("_full", fullView),
            ("_swapPopup", swapView), ("_salePopup", confirm),
            ("_notice", Label(rack, "Notice", "", 0, 123, 800, 48)),
            ("_storeButton", Btn(rack, "Store", "보관", -498, 0, 134)),
            ("_detailButton", Btn(rack, "Open", "상세", 498, 0, 134)),
            ("_toggle", Key("OpenStorage")), ("_cancel", Key("UI/Cancel")),
            ("_shortcuts", Enumerable.Range(1, 5).Select(i => Key("StorageSlot" + i)).ToArray()));
        Wire(root.AddComponent<StorageBinder>(), ("_bar", bar));
        notes.Add("보관함 — 활성 장비와 모루의 드래그 대상, GameInstaller의 공용 판매창 연결");
    }

    Image Gauge(GameObject p, string name, float x, float y, float w, float h)
    {
        var bg = Pic(p, name, "UI19_GaugeBase", x, y, w, h);
        var fill = Pic(bg.gameObject, "Fill", "UI20_GaugeFill", 0, 0, w - 6, h - 6);
        fill.type = Image.Type.Filled;
        fill.fillMethod = Image.FillMethod.Horizontal;
        fill.fillOrigin = 0;
        fill.fillAmount = 0;
        return fill;
    }

    void Codex(GameObject root)
    {
        var book = root.AddComponent<CodexView>();
        var open = Btn(root, "Open", null, -630, 435, 84, 84, "IC05_Book");
        UnityEventTools.AddPersistentListener(open.onClick, book.Toggle);
        var unread = Label(root, "Unread", "", -630, 371, 140, 32, 19);
        var body = Dialog(root, "Book", 1340, 990, "UI01_Panel");
        var sheet = Pic(body, "Sheet", "PN06_OpenBook", 0, 38, 1300, 708).gameObject;
        var title = Label(body, "Title", "", 0, 438, 1080, 54, 31);
        UnityEventTools.AddPersistentListener(Btn(body, "Close", null, 585, 438, 44, 44, "IC08_Close").onClick, book.Close);
        var tabs = new TMP_Text[4];
        var seals = new GameObject[4];
        for (int i = 0; i < tabs.Length; i++)
        {
            var tab = Btn(body, "Tab" + i, "분류", (i - 1.5f) * 293, 352, 278, 64, "UI12_Tab");
            tabs[i] = tab.GetComponentInChildren<TMP_Text>(true);
            seals[i] = Icon(tab.gameObject, "UI16_Seal", 0, 42, 32);
            UnityEventTools.AddIntPersistentListener(tab.onClick, book.Bookmark, i);
        }
        var grid = Node(sheet, "Grid", -320, 8, 564, 480).AddComponent<GridLayoutGroup>();
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = 3;
        grid.cellSize = new Vector2(180, 111);
        grid.spacing = new Vector2(12, 12);
        var cards = new Button[12];
        var art = new Image[cards.Length];
        for (int i = 0; i < cards.Length; i++)
        {
            cards[i] = Btn(grid.gameObject, "Card" + i, null, 0, 0, 180, 111, "UI04_Plate");
            art[i] = Pic(cards[i].gameObject, "Art", null, 0, 19, 60, 60);
            art[i].preserveAspect = true;
            Label(cards[i].gameObject, "Name", "기록", 0, -29, 165, 42, 17);
        }
        var previousPage = Btn(sheet, "Previous", null, -392, -274, 48, 48, "IC09_Prev");
        var nextPage = Btn(sheet, "Next", null, -240, -274, 48, 48, "IC10_Next");
        UnityEventTools.AddIntPersistentListener(previousPage.onClick, book.Turn, -1);
        UnityEventTools.AddIntPersistentListener(nextPage.onClick, book.Turn, 1);
        var links = new CodexLinkView[6];
        for (int i = 0; i < links.Length; i++)
        {
            var link = Btn(sheet, "Link" + i, null, 141 + 180 * (i % 3), -192 - i / 3 * 62, 170, 55);
            links[i] = link.gameObject.AddComponent<CodexLinkView>();
            var tip = Label(body, "Tip" + i, "", 312, 69, 514, 326, 21);
            tip.gameObject.SetActive(false);
            Wire(links[i], ("_button", link), ("_label", Label(link.gameObject, "Name", "", 18, 0, 120, 44, 17)),
                ("_icon", Pic(link.gameObject, "Icon", null, -60, 0, 32, 32)), ("_tooltip", tip));
            link.gameObject.SetActive(false);
        }
        var growth = Node(body, "Growth", 0, -356, 1200, 194);
        var labels = new TMP_Text[6];
        var gauges = new Image[6];
        for (int i = 0; i < labels.Length; i++)
        {
            int x = (i % 3 - 1) * 389;
            int y = 16 - i / 3 * 72;
            labels[i] = Label(growth, "Bonus" + i, "", x, y, 378, 48, 17);
            gauges[i] = Gauge(growth, "Progress" + i, x, y - 30, 360, 12);
        }
        var progress = growth.AddComponent<CodexGrowthView>();
        Wire(progress, ("_labels", labels), ("_gauges", gauges));
        var turn = body.AddComponent<CodexPageEffectsView>();
        Wire(turn, ("_sheet", sheet.transform), ("_seals", seals.Select(s => s.transform).ToArray()),
            ("_dust", Particles(body, "Dust", true)), ("_turnSound", Sound(body, "PageTurn")));
        var cover = Pic(body, "Cover", "PN07_Cover", 0, 0, 1280, 964);
        cover.raycastTarget = true;
        Wire(book, ("_book", body.transform.parent.gameObject), ("_cover", cover.gameObject),
            ("_toggle", Key("OpenCodex")), ("_cancel", Key("UI/Cancel")),
            ("_navigate", Key("UI/Navigate")), ("_wheel", Key("UI/ScrollWheel")),
            ("_unread", unread), ("_tabs", tabs), ("_cards", cards), ("_title", title),
            ("_grid", grid), ("_art", art), ("_previous", previousPage), ("_next", nextPage),
            ("_silhouette", Art("UI16_Seal")), ("_portrait", Pic(sheet, "Portrait", null, 319, 206, 110, 110)),
            ("_detail", Scroll(sheet, "Detail", 319, 0, 550, 276)),
            ("_growth", Label(growth, "Total", "", 0, 75, 1160, 56, 19)),
            ("_growthPanel", progress), ("_seals", seals), ("_effects", turn), ("_links", links),
            ("_goldCover", Icon(body, "PN08_Mark", -570, 432, 60)));

        var overlay = Node(root, "Presentation", 0, 0, 0, 0);
        Stretch(overlay);
        var group = overlay.AddComponent<CanvasGroup>();
        group.alpha = 0;
        group.blocksRaycasts = false;
        var shade = Shade(overlay, "Blocker");
        var stage = Pic(overlay, "Registration", "UI01_Panel", 0, 0, 994, 626).gameObject;
        var badges = new TMP_Text[6];
        var icons = new Image[6];
        for (int i = 0; i < icons.Length; i++)
        {
            float x = (i - 2.5f) * 144;
            icons[i] = Pic(stage, "Icon" + i, null, x, 65, 110, 110);
            icons[i].preserveAspect = true;
            badges[i] = Label(stage, "Badge" + i, "", x, -19, 138, 38, 21);
        }
        var show = overlay.AddComponent<CodexPresentationView>();
        Wire(show, ("_panel", group), ("_shade", shade), ("_icons", icons), ("_badges", badges),
            ("_entryGlow", Pic(stage, "Glow", "UI18_Selected", 0, 0, 994, 626)),
            ("_title", Label(stage, "Title", "", 0, 231, 740, 66, 38)),
            ("_reward", Label(stage, "Reward", "", 0, -168, 878, 166)),
            ("_seals", Enumerable.Range(0, 4).Select(i =>
                Icon(stage, "UI16_Seal", (i - 1.5f) * 74, 164, 48)).ToArray()),
            ("_goldCover", Icon(stage, "PN08_Mark", -394, 213, 80)),
            ("_book", Animate(stage, "Codex/Book", false, "Registration", "Category", "Complete")),
            ("_sparks", Particles(stage, "Sparks", false)), ("_audio", Sound(stage, "RewardSound")));
        Wire(root.AddComponent<CodexBinder>(), ("_book", book), ("_presentation", show));
        notes.Add("도감 — 페이지 넘김과 등록·분류 완성·전체 완성 음원 연결");
    }

    void Result(GameObject root)
    {
        var panel = Dialog(root, "Panel", 1160, 958, "GO01_Result");
        var overview = Node(panel, "Overview", 0, 0, 960, 560);
        var view = root.AddComponent<RunResultView>();
        var retry = Btn(panel, "Retry", "다시 도전", -170, -374, 290, 76, "UI08_Confirm", true);
        var home = Btn(panel, "Home", "타이틀", 170, -374, 290, 76);
        var details = Scroll(panel, "Details", 0, -32, 942, 532);
        // RunResultView는 텍스트만 전환하므로 스크롤 배경은 요약보다 뒤에 둔다.
        overview.transform.SetAsLastSibling();
        Icon(retry.gameObject, "IC25_Retry", -103, 0, 36);
        Icon(home.gameObject, "IC26_Home", -103, 0, 36);
        Icon(panel, "GO02_Ember", -414, 389, 90);
        Wire(view, ("_panel", panel.transform.parent.gameObject),
            ("_title", Label(panel, "Title", "", 0, 389, 696, 72, 40)),
            ("_overview", overview), ("_headline", Label(overview, "Headline", "", 0, 157, 880, 138, 32)),
            ("_growth", Label(overview, "Growth", "", 0, 26, 892, 112)),
            ("_ending", Label(overview, "Ending", "", 0, -107, 908, 144)),
            ("_farewell", Label(overview, "Farewell", "", 0, -242, 906, 104)),
            ("_mythDecoration", Icon(panel, "END03_Record", 414, 389, 96)),
            ("_details", details),
            ("_overviewTab", Btn(panel, "Summary", "요약", -140, 287, 250, 60, "UI12_Tab")),
            ("_detailsTab", Btn(panel, "Stats", "상세", 140, 287, 250, 60, "UI12_Tab")),
            ("_retry", retry), ("_toTitle", home));
        Wire(root.AddComponent<RunResultBinder>(), ("_result", view));
        notes.Add("결과 — RunResultBinder._opening 연결");
    }

    void Pause(GameObject root)
    {
        var view = root.AddComponent<PauseRunView>();
        var pause = Btn(root, "Pause", null, 630, 435, 72, 72, "IC07_Pause");
        var panel = Dialog(root, "Panel", 818, 562, "PN10_Pause");
        Wire(view, ("_pause", pause), ("_panel", panel.transform.parent.gameObject), ("_cancel", Key("UI/Cancel")),
            ("_message", Label(panel, "Message", "", 0, 56, 654, 242, 31)),
            ("_resume", Btn(panel, "Resume", "계속하기", -152, -134, 275, 74, "UI08_Confirm")),
            ("_title", Btn(panel, "Save", "저장 후 타이틀", 152, -134, 275, 74)),
            ("_retry", Btn(panel, "Retry", "저장 재시도", -152, -134, 275, 74)),
            ("_withoutSave", Btn(panel, "Warn", "저장 없이 이동", 152, -134, 275, 74, "UI10_Risk")),
            ("_acceptLoss", Btn(panel, "Accept", "진행 포기", 152, -134, 275, 74, "UI10_Risk")),
            ("_back", Btn(panel, "Back", "돌아가기", -152, -134, 275, 74, "UI09_Cancel")));
        Wire(root.AddComponent<PauseRunBinder>(), ("_view", view));
        notes.Add("일시정지 — PauseRunBinder._shop, _storage, _codex 연결");
    }

    void Final(GameObject root)
    {
        var view = root.AddComponent<FinalChallengeView>();
        var frame = Node(root, "Frame", 0, 0, 1360, 1000);
        var panel = Node(frame, "FinalEnhance", 0, -282, 820, 300);
        var prompt = panel.AddComponent<FinalEnhancePanel>();
        var target = Pic(panel, "Hold", "UI06_Enhance", 0, 0, 408, 100);
        target.raycastTarget = true;
        var hold = target.gameObject.AddComponent<HoldButtonView>();
        Label(target.gameObject, "Label", "최종 강화 도전  ·  1.5초 홀드", 0, 0, 360, 72);
        var fill = Gauge(panel, "Gauge", 0, -79, 405, 28);
        var gauge = fill.transform.parent.gameObject.AddComponent<CanvasGroup>();
        gauge.alpha = 0;
        Wire(hold, ("_fill", fill));
        Wire(prompt, ("_holdButton", hold),
            ("_probabilityText", Label(panel, "Probability", "", 0, 112, 794, 106)));
        panel.SetActive(false);

        var effects = Node(frame, "Effects", 0, 0, 1360, 1000);
        effects.transform.SetAsFirstSibling();
        var dim = Pic(effects, "Surroundings", "FX11_Vignette", 0, 0, 1920, 1080);
        var caption = Node(effects, "Caption", 0, 261, 1000, 180);
        var energy = Icon(effects, "FX10_Aura", 0, 0, 414);
        var rune = Icon(effects, "OB01_Glyph", 0, 0, 264);
        var column = Pic(effects, "Column", "FX08_Beam", 0, 0, 366, 980);
        var block = Shade(root, "EntryBlocker");
        block.GetComponent<Image>().color = Color.clear;
        block.SetActive(false);
        var music = Sound(root, "FinalMusic");
        music.loop = true;
        Wire(view, ("_frame", frame.transform), ("_effects", effects), ("_entryBlocker", block),
            ("_surroundings", dim.gameObject.AddComponent<CanvasGroup>()),
            ("_caption", caption.AddComponent<CanvasGroup>()),
            ("_heading", Label(caption, "Title", "", 0, 44, 900, 74, 44)),
            ("_line", Label(caption, "Line", "", 0, -44, 956, 72, 26)),
            ("_column", column.gameObject.AddComponent<CanvasGroup>()),
            ("_energy", energy.AddComponent<CanvasGroup>()), ("_rune", rune.transform),
            ("_flames", Particles(effects, "Flames", true)), ("_release", Particles(effects, "Release", false)),
            ("_music", music), ("_heartbeat", Sound(root, "Heartbeat")),
            ("_hold", hold), ("_holdFill", fill), ("_gauge", gauge));
        effects.SetActive(false);
        var impact = root.AddComponent<FinalImpactView>();
        var overlay = Node(root, "Impact", 0, 0, 0, 0);
        Stretch(overlay);
        var sword = Icon(overlay, "E20_Excalibur", 0, 0, 310);
        sword.GetComponent<Image>().color = Color.black;
        var shield = Icon(overlay, "FX05_Guard", 0, 0, 470);
        Wire(impact, ("_overlay", overlay), ("_frame", overlay.transform),
            ("_flash", Pic(overlay, "Flash", "FX04_Flash", 0, 0, 1920, 1080).gameObject.AddComponent<CanvasGroup>()),
            ("_shock", Icon(overlay, "FX03_Ring", 0, 0, 398).AddComponent<CanvasGroup>()),
            ("_silhouette", sword.AddComponent<CanvasGroup>()),
            ("_crack", Icon(overlay, "FX06_Crack", 0, 0, 310).AddComponent<CanvasGroup>()),
            ("_shield", shield.AddComponent<CanvasGroup>()),
            ("_caption", Label(overlay, "Protection", "", 0, -275, 672, 80, 36)),
            ("_r11", Icon(shield, "R11_Owl", 0, 0, 126)), ("_r18", Icon(shield, "R18_Heart", 0, 0, 126)),
            ("_rumble", Sound(root, "ImpactSound")));
        shield.transform.SetAsLastSibling();
        overlay.SetActive(false);
        Wire(root.AddComponent<FinalChallengeBinder>(), ("_view", view), ("_hold", hold), ("_impact", impact));
        notes.Add("최종 도전 — ForgeMusicBinder, 최종 음악·심박, GameInstaller의 단일 FinalEnhancePanel 연결");
    }

    var built = new List<string>();
    void Save(string file, Action<GameObject> build)
    {
        string path = rootPath + file + ".prefab";
        if (File.Exists(path) || AssetDatabase.LoadMainAssetAtPath(path) != null)
        {
            notes.Add("기존 파일 유지 — " + path);
            return;
        }
        string folder = file.Split('/')[0];
        if (!AssetDatabase.IsValidFolder(rootPath + folder))
        {
            AssetDatabase.CreateFolder("Assets/02_Prefab", folder);
        }
        var root = Node(null, Path.GetFileName(file), 0, 0, 0, 0);
        try
        {
            Stretch(root);
            build(root);
            PrefabUtility.SaveAsPrefabAsset(root, path, out bool ok);
            if (!ok || AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
            {
                throw new IOException("저장 실패 — " + path);
            }
            built.Add(path);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    var previous = SceneManager.GetActiveScene();
    var temp = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
    try
    {
        if (!SceneManager.SetActiveScene(temp))
        {
            throw new InvalidOperationException("임시 씬 활성화 실패");
        }
        Save("Shop/Shop", Shop);
        Save("Storage/Storage", Storage);
        Save("Codex/Codex", Codex);
        Save("GameFlow/RunResult", Result);
        Save("GameFlow/PauseRun", Pause);
        Save("GameFlow/FinalChallenge", Final);
    }
    finally
    {
        SceneManager.SetActiveScene(previous);
        EditorSceneManager.CloseScene(temp, true);
    }
    return string.Join("\n", built.Concat(notes));
}
