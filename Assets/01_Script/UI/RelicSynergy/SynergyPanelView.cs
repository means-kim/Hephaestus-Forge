using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class SynergyPanelView : MonoBehaviour
{
    [SerializeField] private SynergyVisualCatalog _catalog;
    [SerializeField] private Image _panel;
    [SerializeField] private TMP_Text _activeCount;
    [SerializeField] private SynergyBadgeView[] _rows;
    [SerializeField] private SynergyBadgeView[] _hud;
    [SerializeField] private SynergyActivationEffectView _completion;
    [SerializeField] private SynergyTriggerEffectView[] _triggers;

    private Func<UniTask<SynergyStatus[]>> _status;
    private Func<int, UniTask<RelicStatSummary>> _summary;
    private SynergyConfigDto _config;
    private Func<string, SynergyDto> _rule;
    private Func<string, string> _relicName;
    private Func<string, string> _hint;
    private Func<int> _combo;
    private SynergyStatus[] _snapshot = Array.Empty<SynergyStatus>();
    private UserRelicDto[] _slots = Array.Empty<UserRelicDto>();
    private int _revision;
    private int _nextTrigger;
    private SynergyChangeDto _lastChange;
    // 같은 응답의 재전달만 막는다. 같은 시너지의 새 구매와 재활성화는 별개다.
    private readonly ConditionalWeakTable<SynergyChangeDto, object> _presented = new();

    public void Initialize(GetSynergyStatusUseCase status, GetRelicSummaryUseCase summary, SynergyConfigDto config,
        Func<string, SynergyDto> rule, Func<string, string> relicName, Func<string, string> hint, Func<int> combo)
    {
        if (_status != null)
        {
            CancelPlayback();
        }
        _status = status.ExecuteAsync;
        _summary = summary.ExecuteAsync;
        _config = config;
        _rule = rule;
        _relicName = relicName;
        _hint = hint;
        _combo = combo;
        _panel.sprite = _catalog.Get("UI01");
        _panel.type = Image.Type.Sliced;
    }

    // 복원과 장비 상태 변경은 완성 이벤트를 만들지 않는다.
    public async UniTask RefreshAsync()
    {
        int revision = ++_revision;
        var status = await _status();
        if (this == null || revision != _revision)
        {
            return;
        }

        var summary = await _summary(_combo());
        if (this == null || revision != _revision)
        {
            return;
        }

        _snapshot = status;
        _slots = summary.Slots;
        var owned = new HashSet<string>(summary.Slots.Select(s => s.RelicId));
        int active = 0;
        int row = 0;
        foreach (var item in status.OrderBy(s => _rule(s.SynergyId).SortOrder))
        {
            var rule = _rule(item.SynergyId);
            bool hidden = item.Discovery == SynergyDiscoveryState.Undiscovered;
            string details = SynergyDisplay.Details(item, rule, owned, _relicName, _hint(item.SynergyId));
            _rows[row++].Show(_catalog, rule, hidden, details);
            if (item.IsActive)
            {
                _hud[active++].Show(_catalog, rule, false);
            }
        }

        _activeCount.text = $"활성 시너지 {active}개";
        for (; active < _hud.Length; active++)
        {
            _hud[active].gameObject.SetActive(false);
        }

        for (; row < _rows.Length; row++)
        {
            _rows[row].gameObject.SetActive(false);
        }
    }

    // ShopEffectView가 유물 획득 연출 직후 호출한다.
    public async UniTask CompleteAsync(SynergyChangeDto change)
    {
        if (change == null || !isActiveAndEnabled)
        {
            throw new OperationCanceledException();
        }
        if (_presented.TryGetValue(change, out _))
        {
            throw new OperationCanceledException();
        }

        _presented.Add(change, new object());
        _lastChange = change;
        await RefreshAsync();
        CheckPurchase(change);

        var ids = SynergyDisplay.CelebrationIds(change, _snapshot);
        if (ids.Length > 0 && _completion != null)
        {
            float duration = (float)SynergyDisplay.Duration(change, _config);
            await _completion.PlayAsync(_catalog, ids.Select(_rule).ToArray(), duration, _slots);
            CheckPurchase(change);
        }
    }

    private void CheckPurchase(SynergyChangeDto change)
    {
        if (this == null || _lastChange != change)
        {
            throw new OperationCanceledException();
        }
    }

    // 실제 발동한 결과만 전달받는다. 소진 직후 비활성화된 유물도 표시한다.
    public void PlayResult(EnhancePresentationPlan plan)
    {
        if (plan?.Result == null)
        {
            return;
        }
        PlayTriggers(plan.TriggeredSynergyIds, plan.Result);
    }

    public void PlayTriggers(IEnumerable<string> triggeredIds) => PlayTriggers(triggeredIds, null);

    private void PlayTriggers(IEnumerable<string> triggeredIds, EnhanceResultDto result)
    {
        if (!isActiveAndEnabled || _triggers == null)
        {
            return;
        }
        if (_triggers.Length == 0 || triggeredIds == null)
        {
            return;
        }
        if (_rule == null)
        {
            return;
        }

        foreach (string id in TriggerOrder(triggeredIds, result))
        {
            for (int i = 0; i < _triggers.Length; i++)
            {
                var view = _triggers[_nextTrigger % _triggers.Length];
                _nextTrigger = (_nextTrigger + 1) % _triggers.Length;
                if (view == null || !view.isActiveAndEnabled)
                {
                    continue;
                }
                view.Play(_catalog, _rule(id), result);
                break;
            }
        }
    }

    public static IEnumerable<string> TriggerOrder(IEnumerable<string> ids, EnhanceResultDto result)
    {
        var normal = ids.Where(id => !string.IsNullOrEmpty(id) && id != "S05").Distinct();
        // 표시 칸보다 발동이 많아도 마지막에 배치한 재탄생은 덮어쓰지 않는다.
        return SynergyTriggerEffectView.CanShowRebirth(result) ? normal.Append("S05") : normal;
    }

    private void OnDisable() => CancelPlayback();

    private void CancelPlayback()
    {
        _revision++;
        _nextTrigger = 0;
        if (_triggers != null)
        {
            foreach (var view in _triggers)
            {
                if (view != null)
                {
                    view.CancelPlayback();
                }
            }
        }
        if (_lastChange != null)
        {
            _lastChange = null;
            if (_completion != null)
            {
                _completion.CancelPlayback();
            }
        }
    }
}
