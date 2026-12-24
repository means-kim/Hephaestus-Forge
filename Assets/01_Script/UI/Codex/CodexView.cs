using System;
using System.Linq;
using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// 닫힌 상태에서도 단축키와 진행 저장을 받도록 상시 활성 객체에 연결한다.
public class CodexView : MonoBehaviour
{
    private static readonly string[] Categories = { "equipment", "relic", "synergy", "buff" };
    private static readonly string[] CategoryNames = { "장비", "유물", "시너지", "버프" };
    private static readonly Color TabText = new Color32(38, 17, 42, 255);
    private static readonly Color SelectedTabText = new Color32(255, 231, 190, 255);
    private const float DetailHeight = 222;
    private const float LinkRowHeight = 52;

    [SerializeField] private GameObject _book;
    [SerializeField] private GameObject _cover;
    [SerializeField] private InputActionReference _toggle;
    [SerializeField] private InputActionReference _cancel;
    [SerializeField] private InputActionReference _navigate;
    [SerializeField] private InputActionReference _wheel;
    [SerializeField] private TMP_Text _unread;
    [SerializeField] private TMP_Text[] _tabs;
    [SerializeField] private GameObject[] _tabMarks = Array.Empty<GameObject>();
    [SerializeField] private GameObject[] _tabBadges = Array.Empty<GameObject>();
    [SerializeField] private Button[] _cards;
    [SerializeField] private GridLayoutGroup _grid;
    [SerializeField] private Image[] _art = Array.Empty<Image>();
    [SerializeField] private GameObject[] _newMarks = Array.Empty<GameObject>();
    [SerializeField] private RectTransform _selection;
    [SerializeField] private Image _portrait;
    [SerializeField] private Sprite _silhouette;
    [SerializeField] private Button _previous;
    [SerializeField] private Button _next;
    [SerializeField] private TMP_Text _pageNumber;
    [SerializeField] private TMP_Text _name;
    [SerializeField] private TMP_Text _stage;
    [SerializeField] private TMP_Text _detail;
    [SerializeField] private TMP_Text _category;
    [SerializeField] private Image _categoryFill;
    [SerializeField] private TMP_Text _total;
    [SerializeField] private TMP_Text _growth;
    [SerializeField] private CodexGrowthView _growthPanel;
    [SerializeField] private GameObject[] _seals = Array.Empty<GameObject>();
    [SerializeField] private GameObject _goldCover;
    [SerializeField] private CodexPageEffectsView _effects;
    [SerializeField] private GameFeelArtCatalog _gameFeelArt;
    private CodexPageEffectsView _bookMotion;
    private CodexProgressGauge _totalProgress;
    private CodexProgressGauge[] _tabProgress = Array.Empty<CodexProgressGauge>();
    private int _highest;
    [SerializeField] private CodexLinkView[] _links = Array.Empty<CodexLinkView>();
    private NavigateCodexLinkUseCase _navigateLink;
    private OpenCodexUseCase _open;
    private EnterCodexCategoryUseCase _enter;
    private GetCodexViewUseCase _get;
    private CodexPage _page;
    private double _nextSave;
    private bool _unfocused;
    private bool _paused;
    private bool _showingCover;
    private bool _layoutChanged;
    private bool _listening;
    private int _session;
    private string _selected;
    private ScrollRect _detailScroll;
    internal Func<string, Sprite> ResolveIcon { get; set; }
    internal Sprite GaugeSprite => _growthPanel != null ? _growthPanel.GaugeSprite : null;

    internal bool SharedCancel { get; set; }
    internal event Action Opened;
    public event Action<string> ContentSelected;

    public void Bind(OpenCodexUseCase open, EnterCodexCategoryUseCase enter, GetCodexViewUseCase get,
        NavigateCodexLinkUseCase navigateLink)
    {
        if (_open != null)
        {
            throw new InvalidOperationException("이미 연결된 도감 화면입니다.");
        }

        _open = open;
        _enter = enter;
        _get = get;
        _navigateLink = navigateLink;
        BindArt();
        BindProgress();
        _book.SetActive(false);
        _cover.SetActive(false);
        if (_grid != null)
        {
            _grid.startAxis = GridLayoutGroup.Axis.Horizontal;
            _grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            _grid.constraintCount = 3;
        }
        for (int i = 0; i < _cards.Length; i++)
        {
            int index = i;
            _cards[i].onClick.AddListener(() => Select(index, true));
        }

        if (isActiveAndEnabled)
        {
            Listen();
        }
    }

    private void BindProgress()
    {
        var sprite = GaugeSprite;
        if (sprite == null)
        {
            return;
        }
        // 전체 수집률과 탭 글자의 자식으로 두어 첫 표지보다 뒤에 그린다.
        _totalProgress = new CodexProgressGauge(_total.transform, sprite, new Vector2(200, 8), new Vector2(118, 0));
        _tabProgress = _tabs.Select(tab => new CodexProgressGauge(tab.transform, sprite, new Vector2(180, 6),
            new Vector2(0, -19))).ToArray();
    }

    private void BindArt()
    {
        if (_gameFeelArt == null)
        {
            return;
        }
        CodexArt.Apply(_goldCover, _gameFeelArt.Find("UI30")?.FrameAt(0));
        var frames = CodexArt.Frames(_gameFeelArt, "SS17", 8);
        if (frames == null)
        {
            return;
        }
        // 책을 닫으면 본문이 비활성화되므로 상시 활성인 도감 루트에서 역순까지 재생한다.
        var overlay = CodexArt.Layer(transform, "SS17", new Vector2(1500, 740), new Vector2(0, -8));
        // 펼친 책과 같은 크기로 늘려 재생이 끝날 때 어긋나 보이지 않게 한다.
        overlay.preserveAspect = false;
        overlay.enabled = false;
        // 본문이 독립 캔버스이면 형제 순서만으로는 펼침 그림이 그 위에 보이지 않는다.
        if (_book.TryGetComponent<Canvas>(out var bookCanvas) && bookCanvas.overrideSorting)
        {
            var motionCanvas = overlay.gameObject.AddComponent<Canvas>();
            motionCanvas.overrideSorting = true;
            motionCanvas.sortingLayerID = bookCanvas.sortingLayerID;
            motionCanvas.sortingOrder = bookCanvas.sortingOrder + 1;
        }
        _bookMotion = overlay.gameObject.AddComponent<CodexPageEffectsView>();
        _bookMotion.BindBook(overlay, frames);
        if (_effects != null)
        {
            _effects.Opening = _bookMotion;
        }
    }

    private void OnEnable()
    {
        if (_open != null)
        {
            Listen();
        }
    }

    private void Listen()
    {
        if (_listening)
        {
            return;
        }

        _listening = true;
        _toggle.action.performed += ToggleKey;
        if (!SharedCancel)
        {
            _cancel.action.performed += Cancel;
        }
        _navigate.action.performed += Navigate;
        _wheel.action.performed += Wheel;
        _get.Changed += Redraw;
        Redraw();
    }

    public void Toggle()
    {
        if (!_listening)
        {
            return;
        }

        if (_open.IsOpen)
        {
            Close();
            return;
        }

        OpenAsync().Forget();
    }

    public void UpdateHighestLevel(int highest)
    {
        _highest = highest;
        Redraw();
    }

    public void Close()
    {
        if (_open.ReadingSuspended)
        {
            return;
        }
        if (_showingCover || !_open.IsOpen)
        {
            return;
        }

        EndSession();
        PlayBook(true);
    }

    private void PlayBook(bool reverse)
    {
        var motion = _bookMotion != null ? _bookMotion : _effects;
        if (motion != null)
        {
            motion.PlayBook(reverse);
        }
    }

    internal void EndSession()
    {
        ++_session;
        _page = null;
        _selected = null;
        _showingCover = false;
        _open.Close();
        ResetEffects();
        if (_cover != null)
        {
            _cover.SetActive(false);
        }
        if (_book != null)
        {
            _book.SetActive(false);
        }
    }

    private void ResetEffects()
    {
        if (_bookMotion != null)
        {
            _bookMotion.Stop();
        }
        if (_effects != null)
        {
            _effects.Stop();
        }
    }

    public void Bookmark(int index)
    {
        if (_open.ReadingSuspended)
        {
            return;
        }
        if (_open.IsOpen && !_showingCover && index >= 0 && index < Categories.Length)
        {
            DisplayAsync(Categories[index]).Forget();
        }
    }

    public void Turn(int step)
    {
        if (_open?.ReadingSuspended == true)
        {
            return;
        }
        if (step == 0 || _page == null)
        {
            return;
        }

        int next = Math.Clamp(_page.Index + step, 0, _page.Pages - 1);
        if (next != _page.Index && !_showingCover)
        {
            DrawAsync(_page.Category, next).Forget();
        }
    }

    private async UniTask OpenAsync()
    {
        if (!await _open.ExecuteAsync())
        {
            return;
        }

        int session = ++_session;
        if (_bookMotion != null)
        {
            _bookMotion.Stop();
        }
        _book.SetActive(true);
        FitBook();
        Opened?.Invoke();
        if (_effects != null)
        {
            _effects.SetComplete(_get.Growth.IsComplete);
        }
        if (!_open.CoverSeen)
        {
            _showingCover = true;
            _cover.SetActive(true);
            _open.MarkCover();
            while (!_open.AdvanceCover(Time.unscaledTimeAsDouble, !_unfocused && !_paused))
            {
                await UniTask.NextFrame(cancellationToken: destroyCancellationToken);
                if (session != _session || _cover == null)
                {
                    return;
                }
                if (!_open.IsOpen || !_open.CoverSeen)
                {
                    EndSession();
                    return;
                }
            }

            _cover.SetActive(false);
            _showingCover = false;
        }

        PlayBook(false);
        await DisplayAsync(_open.LastCategory);
    }

    private void OnRectTransformDimensionsChange() => _layoutChanged = true;

    private void LateUpdate()
    {
        if (_book == null || !_book.activeInHierarchy)
        {
            return;
        }
        if (!_layoutChanged && _open?.ReadingSuspended != true)
        {
            return;
        }
        foreach (var link in _links)
        {
            if (link != null)
            {
                link.HideTooltip();
            }
        }
        if (_layoutChanged)
        {
            FitBook();
        }
    }

    private void FitBook()
    {
        // 차단막은 전체 화면에 두고 표지·상세·닫기가 함께 있는 책만 축소한다.
        if (_cover == null || _cover.transform.parent is not RectTransform surface)
        {
            return;
        }
        if (surface.parent != _book.transform || _book.transform is not RectTransform book)
        {
            return;
        }
        Vector2 size = book.rect.size;
        if (size.x <= 0 || size.y <= 0)
        {
            return;
        }
        float fit = Mathf.Min(size.x / surface.rect.width, size.y / surface.rect.height);
        surface.localScale = Vector3.one * Mathf.Min(1f, fit);
        _layoutChanged = false;
    }

    private async UniTask DisplayAsync(string category)
    {
        await DrawAsync(category, 0);
        if (_book.activeInHierarchy)
        {
            _enter.Display(category);
        }
    }

    private void Redraw()
    {
        _unread.text = _get.Unread > 0 ? $"NEW {_get.Unread}" : "";
        if (_get.Growth != null)
        {
            if (_book.activeInHierarchy && _effects != null)
            {
                _effects.SetComplete(_get.Growth.IsComplete);
            }

            if (_goldCover != null)
            {
                _goldCover.SetActive(_get.Growth.IsComplete);
            }
            for (int i = 0; i < Math.Min(_seals.Length, Categories.Length); i++)
            {
                if (_seals[i] != null)
                {
                    _seals[i].SetActive(_get.Growth.CompletedCategories?.Contains(Categories[i]) == true);
                }
            }
        }

        if (_page != null)
        {
            DrawAsync(_page.Category, _page.Index).Forget();
        }
    }

    private async UniTask DrawAsync(string category, int page)
    {
        Render(await _get.ExecuteAsync(category, page));
    }

    private void Render(CodexPage page)
    {
        bool pageChanged = _page == null || page.Category != _page.Category || page.Index != _page.Index;
        if (pageChanged)
        {
            _selected = null;
            if (_effects != null)
            {
                _effects.ClearReveals();
            }
        }
        if (_previous != null)
        {
            _previous.interactable = page.Index > 0;
        }
        if (_next != null)
        {
            _next.interactable = page.Index + 1 < page.Pages;
        }
        if (_page != null && _effects != null)
        {
            int category = Array.IndexOf(Categories, page.Category);
            int offset = category - Array.IndexOf(Categories, _page.Category);
            if (offset == 0)
            {
                _effects.Turn(page.Index - _page.Index, category);
            }
            else
            {
                _effects.TurnTab(offset, category);
            }
        }

        _page = page;
        var g = _page.Growth;
        _growthPanel.Show(_get.GrowthRows(_highest));
        _pageNumber.text = $"{_page.Index + 1} / {_page.Pages}";
        _total.text = $"전체 {g.Registered}/{g.Target} ({_page.Percent}%)";
        _growth.text = $"다음 회차 골드 +{g.GoldBonus} · 에테르 +{g.EtherBonus} · 무료 갱신 {g.FreeRefreshMax}회\n"
            + $"희귀 +{g.RareBonus * 100:F2}%p · 전설 +{g.LegendaryBonus * 100:F2}%p · 버프 +{g.BuffBonus:P1}";
        ShowOverview();
        if (pageChanged)
        {
            ResetDetailScroll();
        }

        _totalProgress?.Show(_page.Percent);
        HideLinks();
        DrawTabs();

        for (int i = 0; i < _cards.Length; i++)
        {
            bool visible = i < _page.Cards.Length;
            _cards[i].gameObject.SetActive(visible);
            if (visible)
            {
                var card = _page.Cards[i];
                if (i < _art.Length && _art[i] != null)
                {
                    DrawIcon(_art[i], card);
                    if (_effects != null && card.ShowArtwork && _art[i].enabled && _get.TakeReveal(card.ContentId))
                    {
                        _effects.Reveal(_art[i]);
                    }
                }
                _cards[i].GetComponentInChildren<TMP_Text>().text = $"{card.Number}  {card.Name}";
                if (i < _newMarks.Length)
                {
                    _newMarks[i].SetActive(card.IsNew);
                }
            }
        }
        int selected = Array.FindIndex(page.Cards, card => card.ContentId == _selected);
        if (selected >= 0)
        {
            Select(selected, false);
        }
    }

    private void DrawTabs()
    {
        var config = _get.Config;
        for (int i = 0; i < Categories.Length; i++)
        {
            string key = Categories[i];
            bool selected = key == _page.Category;
            int percent = _page.CategoryPercent(key, config);
            _page.Unread.TryGetValue(key, out int unread);
            _tabs[i].text = CategoryNames[i];
            _tabs[i].color = selected ? SelectedTabText : TabText;
            if (i < _tabMarks.Length)
            {
                _tabMarks[i].SetActive(selected);
            }
            if (i < _tabBadges.Length)
            {
                _tabBadges[i].SetActive(unread > 0);
                _tabBadges[i].GetComponentInChildren<TMP_Text>(true).text = unread.ToString();
            }
            if (i < _tabProgress.Length)
            {
                _tabProgress[i].Show(percent);
            }
            if (selected)
            {
                _category.text = $"{CategoryNames[i]} {_page.Growth.Counts[key]}/{CodexPage.CategoryTarget(key, config)} ({percent}%)"
                    + (_page.AllBuffLevels && key == "buff" ? " · 모든 버프 Lv.5 획득" : "");
                _categoryFill.fillAmount = percent / 100f;
            }
        }
    }

    // 고른 항목이 없으면 오른쪽 페이지에 영구 성장 합계를 보인다.
    private void ShowOverview()
    {
        _name.text = "영구 성장 현황";
        _stage.text = "";
        _detail.text = "";
        _growth.gameObject.SetActive(true);
        _selection.gameObject.SetActive(false);
        if (_portrait != null)
        {
            _portrait.enabled = false;
        }
    }

    private void ShowHeading(int index, CodexCard card)
    {
        if (_name == null || _selection == null)
        {
            return;
        }
        _name.text = card.Heading;
        _stage.text = card.StageText();
        _growth.gameObject.SetActive(false);
        _selection.position = _cards[index].transform.position;
        _selection.gameObject.SetActive(true);
    }

    // 연관 항목이 차지하는 줄만큼 설명 영역을 줄인다.
    private void FitDetail(int links)
    {
        var scroll = DetailScroll();
        if (scroll != null)
        {
            var area = (RectTransform)scroll.transform;
            float height = DetailHeight - (LinkRowHeight * Mathf.CeilToInt(links / 3f));
            area.sizeDelta = new Vector2(area.sizeDelta.x, height);
        }
    }

    private void DrawIcon(Image image, CodexCard card)
    {
        image.sprite = card.ShowArtwork ? ResolveIcon?.Invoke(card.ContentId) : _silhouette;
        image.color = card.ShowArtwork ? Color.white : Color.black;
        image.enabled = image.sprite != null;
    }

    private void Select(int index, bool userInitiated)
    {
        if (userInitiated && _open.ReadingSuspended)
        {
            return;
        }
        if (_page == null || index < 0 || index >= _page.Cards.Length || _showingCover)
        {
            return;
        }
        var card = _page.Cards[index];
        bool changed = _selected != card.ContentId;
        _selected = card.ContentId;
        if (_portrait != null)
        {
            DrawIcon(_portrait, card);
        }
        HideLinks();
        ShowHeading(index, card);
        FitDetail(0);
        _detail.text = card.BodyText();
        // 저장 응답으로 같은 항목을 다시 그릴 때는 읽던 위치를 유지한다.
        if (changed)
        {
            ResetDetailScroll();
        }
        if (userInitiated)
        {
            ContentSelected?.Invoke(card.ContentId);
        }
        if (!card.Registered && !card.Discovered)
        {
            return;
        }

        var targets = _navigateLink.Related(card.ContentId);
        FitDetail(Math.Min(_links.Length, targets.Length));
        for (int i = 0; i < Math.Min(_links.Length, targets.Length); i++)
        {
            var target = targets[i];
            if (_links[i].Icon != null)
            {
                DrawIcon(_links[i].Icon, target);
            }
            _links[i].Show(target, () => FollowAsync(card.ContentId, target.ContentId).Forget());
        }

        if (card.Highest.HasValue)
        {
            _detail.text += $"\n획득 레벨 {string.Join(", ", card.Levels)} · 최고 Lv.{card.Highest}";
        }

        foreach (var level in card.BuffLevels)
        {
            string color = card.Levels.Contains(level.Level) ? "#26112A" : "#7F6758";
            string marker = card.Highest == level.Level ? "★ " : "";
            _detail.text += $"\n<color={color}>{marker}Lv.{level.Level}  {LevelText(level)}</color>";
        }
    }

    private ScrollRect DetailScroll()
    {
        if (_detailScroll == null)
        {
            _detailScroll = _detail.GetComponentInParent<ScrollRect>(true);
        }
        return _detailScroll;
    }

    private void ResetDetailScroll()
    {
        var scroll = DetailScroll();
        if (scroll != null)
        {
            scroll.StopMovement();
            scroll.verticalNormalizedPosition = 1;
        }
    }

    private static string LevelText(CodexBuffLevelDto level)
    {
        string value = "";
        if (level.EffectValue.HasValue)
        {
            value = level.BuffId switch
            {
                "B06" or "B07" => $"+{level.EffectValue}단계",
                "B01" or "B02" => $"+{level.EffectValue * 100:0.##}%p",
                _ => $"{level.EffectValue * 100:0.##}% 감소"
            };
        }

        if (level.DurationMs.HasValue)
        {
            return $"{value}  {level.DurationMs / 1000m:0.##}초";
        }

        return level.Uses.HasValue ? $"{value}  {level.Uses}회" : value;
    }

    private void HideLinks()
    {
        foreach (var link in _links)
        {
            link.gameObject.SetActive(false);
        }
    }

    private async UniTask FollowAsync(string origin, string target)
    {
        if (_open.ReadingSuspended)
        {
            return;
        }
        var page = await _navigateLink.ExecuteAsync(origin, target);
        if (!_book.activeInHierarchy)
        {
            return;
        }

        Render(page);
        _enter.Display(page.Category);
        Select(Array.FindIndex(_page.Cards, c => c.ContentId == target), true);
    }

    private void ToggleKey(InputAction.CallbackContext context) => Toggle();
    private void Cancel(InputAction.CallbackContext context) => Close();
    private void Navigate(InputAction.CallbackContext context) => Turn(Math.Sign(context.ReadValue<Vector2>().x));

    private void Wheel(InputAction.CallbackContext context)
    {
        // 휠 입력은 화면 전체에서 들어오므로 상세를 읽는 중이면 목록 페이지를 넘기지 않는다.
        if (context.control.device is Mouse mouse && IsReadingDetail(mouse.position.ReadValue()))
        {
            return;
        }
        Turn(-Math.Sign(context.ReadValue<Vector2>().y));
    }

    private bool IsReadingDetail(Vector2 pointer)
    {
        if (_selected == null)
        {
            return false;
        }
        var scroll = DetailScroll();
        if (scroll == null)
        {
            return false;
        }
        var canvas = scroll.GetComponentInParent<Canvas>().rootCanvas;
        var camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        return RectTransformUtility.RectangleContainsScreenPoint((RectTransform)scroll.transform, pointer, camera);
    }

    private void Update()
    {
        if (_enter != null && Time.unscaledTimeAsDouble >= _nextSave)
        {
            _nextSave = Time.unscaledTimeAsDouble + 5;
            _enter.FlushAsync().Forget();
        }
    }

    private void OnApplicationFocus(bool focused)
    {
        if (!focused && !_unfocused && !_paused && _enter != null)
        {
            _open.PauseCover();
            _enter.FlushAsync().Forget();
        }
        _unfocused = !focused;
    }

    private void OnApplicationPause(bool paused)
    {
        if (paused && !_paused && !_unfocused && _enter != null)
        {
            _open.PauseCover();
            _enter.FlushAsync().Forget();
        }
        _paused = paused;
    }

    private void OnApplicationQuit()
    {
        if (_enter != null)
        {
            _enter.FlushAsync().Forget();
        }
    }

    private void OnDisable()
    {
        if (!_listening)
        {
            return;
        }

        _listening = false;
        if (_toggle != null && _toggle.action != null)
        {
            _toggle.action.performed -= ToggleKey;
        }
        if (!SharedCancel && _cancel != null && _cancel.action != null)
        {
            _cancel.action.performed -= Cancel;
        }
        if (_navigate != null && _navigate.action != null)
        {
            _navigate.action.performed -= Navigate;
        }
        if (_wheel != null && _wheel.action != null)
        {
            _wheel.action.performed -= Wheel;
        }
        _get.Changed -= Redraw;
        EndSession();
        // 타이틀로 나가면 이 화면의 주기 저장도 중단된다.
        _enter.FlushAsync().Forget();
    }
}
