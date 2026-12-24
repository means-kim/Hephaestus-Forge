using System;
using System.Linq;
using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 보관함 창 안에서 자동 보관 목표를 고르고 켜거나 끈다. 켜기 전에는 고른 숫자를 저장하지 않는다.
public class TargetLevelPanel : MonoBehaviour
{
    private const int DefaultLevel = 15;
    private const string SavingText = "저장 중";

    [SerializeField] private StepButton[] _stepButtons;
    [SerializeField] private Button _enableButton;
    [SerializeField] private Button _disableButton;
    [SerializeField] private TMP_Text _levelText;
    [SerializeField] private TMP_Text _statusText;
    [SerializeField] private GameObject _autoSaleNotice;

    private SetEnhanceTargetUseCase _setEnhanceTargetUseCase;
    private GetEnhanceDisplayUseCase _getEnhanceDisplayUseCase;
    private int _level;
    private bool _hasTarget;
    private bool _saving;
    private TargetPressGuard[] _guards;

    public void Initialize(
        SetEnhanceTargetUseCase setEnhanceTargetUseCase, GetEnhanceDisplayUseCase getEnhanceDisplayUseCase)
    {
        Unsubscribe();
        _setEnhanceTargetUseCase = setEnhanceTargetUseCase;
        _getEnhanceDisplayUseCase = getEnhanceDisplayUseCase;
        _getEnhanceDisplayUseCase.Changed += Refresh;
        _getEnhanceDisplayUseCase.Restored += Restore;
        _enableButton.onClick.AddListener(EnableTarget);
        _disableButton.onClick.AddListener(DisableTarget);
        foreach (StepButton step in _stepButtons)
        {
            step.Click = () => Select(_level + step.Amount);
            step.Button.onClick.AddListener(step.Click);
        }

        _guards ??= _stepButtons.Select(step => step.Button).Append(_enableButton).Append(_disableButton)
            .Select(button => button.gameObject.AddComponent<TargetPressGuard>()).ToArray();
    }

    private void OnEnable()
    {
        if (_setEnhanceTargetUseCase == null)
        {
            return;
        }
        _setEnhanceTargetUseCase.SetOpen(true);
        SelectSaved();
        Refresh();
    }

    // 보관함이 무엇으로 닫혀도 강화 입력을 돌려준다.
    private void OnDisable() => _setEnhanceTargetUseCase?.SetOpen(false);

    private void EnableTarget() =>
        ApplyAsync(_enableButton, () => _setEnhanceTargetUseCase.EnableAsync(_level)).Forget();

    private void DisableTarget() => ApplyAsync(_disableButton, _setEnhanceTargetUseCase.DisableAsync).Forget();

    // 입력 잠금은 따로 알려 주지 않으므로 창이 열린 동안 확인한다.
    private void Update()
    {
        if (_setEnhanceTargetUseCase != null)
        {
            RefreshButtons();
        }
    }

    private void RefreshButtons()
    {
        bool canSave = !_saving && _setEnhanceTargetUseCase.CanSave;
        _enableButton.interactable = canSave;
        _disableButton.interactable = canSave && _hasTarget;
        foreach (StepButton step in _stepButtons)
        {
            step.Button.interactable = !_saving && _setEnhanceTargetUseCase.CanStep(_level, step.Amount);
        }
    }

    private static void Remove(Button button, UnityEngine.Events.UnityAction action)
    {
        if (button != null && action != null)
        {
            button.onClick.RemoveListener(action);
        }
    }

    private void OnDestroy() => Unsubscribe();

    private void Unsubscribe()
    {
        Remove(_enableButton, EnableTarget);
        Remove(_disableButton, DisableTarget);
        foreach (StepButton step in _stepButtons ?? Array.Empty<StepButton>())
        {
            if (step != null)
            {
                Remove(step.Button, step.Click);
            }
        }
        if (_getEnhanceDisplayUseCase != null)
        {
            _getEnhanceDisplayUseCase.Changed -= Refresh;
            _getEnhanceDisplayUseCase.Restored -= Restore;
        }
    }

    private void Refresh()
    {
        if (!gameObject.activeSelf)
        {
            return;
        }
        int? target = _getEnhanceDisplayUseCase.Execute().TargetLevel;
        _hasTarget = target.HasValue;
        _statusText.text = EnhanceText.GetTarget(target);
        RefreshButtons();
        _autoSaleNotice.SetActive(_setEnhanceTargetUseCase.WarnsAutoSale(_level));
    }

    // 새 회차나 저장 거절로 상태를 다시 받으면 저장된 목표로 되돌린다.
    private void Restore()
    {
        foreach (TargetPressGuard guard in _guards)
        {
            guard.Drop();
        }
        SelectSaved();
    }

    private void SelectSaved()
    {
        if (gameObject.activeSelf)
        {
            Select(_setEnhanceTargetUseCase.TargetLevel ?? DefaultLevel);
        }
    }

    private void Select(int level)
    {
        (int min, int max) = _setEnhanceTargetUseCase.Range;
        _level = Mathf.Clamp(level, min, max);
        _levelText.text = $"+{_level}";
        RefreshButtons();
        _autoSaleNotice.SetActive(_setEnhanceTargetUseCase.WarnsAutoSale(_level));
    }

    // 저장된 목표는 서버 상태가 바뀐 알림을 받아 표시한다.
    private async UniTaskVoid ApplyAsync(Button button, Func<UniTask<bool>> apply)
    {
        if (_saving)
        {
            return;
        }

        var label = button.GetComponentInChildren<TMP_Text>(true);
        string text = label != null ? label.text : null;
        _saving = true;
        RefreshButtons();
        if (label != null)
        {
            label.text = SavingText;
        }
        try
        {
            await apply();
        }
        catch (Exception exception) when (exception is RequestAbandonedException or AuthFailureException)
        {
            // 요청 실패 안내와 로그인 화면 이동은 공통 화면이 맡는다.
            Debug.LogWarning(exception);
        }
        finally
        {
            _saving = false;
            if (label != null)
            {
                label.text = text;
            }
        }
    }

    [Serializable]
    private class StepButton
    {
        public Button Button;
        public int Amount;
        [NonSerialized] public UnityEngine.Events.UnityAction Click;
    }
}
