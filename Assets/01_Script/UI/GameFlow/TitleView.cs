using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class TitleView : MonoBehaviour
{
    [SerializeField] private TMP_Text _logo;
    [SerializeField] private RectTransform _hammer;
    [SerializeField] private Button _start;
    [SerializeField] private Button _resume;
    [SerializeField] private Button _newGame;
    [SerializeField] private Button _exit;
    [SerializeField] private GameObject _confirmation;
    [SerializeField] private Button _confirm;
    [SerializeField] private Button _cancel;
    [SerializeField] private CanvasGroup _menu;

    private Quaternion _rest;
    private float _time;

    public event Action StartRequested;
    public event Action ResumeRequested;
    public event Action ReplaceRequested;
    public event Action ExitRequested;

    private void Awake()
    {
        _rest = _hammer.localRotation;
        _start.onClick.AddListener(() => StartRequested?.Invoke());
        _resume.onClick.AddListener(() => ResumeRequested?.Invoke());
        _newGame.onClick.AddListener(() => ConfirmReplacement(true));
        _cancel.onClick.AddListener(() => ConfirmReplacement(false));
        _confirm.onClick.AddListener(Replace);
        _exit.onClick.AddListener(() => ExitRequested?.Invoke());
    }

    public void Show(bool hasSave, bool codexComplete)
    {
        ConfirmReplacement(false);
        _start.gameObject.SetActive(!hasSave);
        _resume.gameObject.SetActive(hasSave);
        _newGame.gameObject.SetActive(hasSave);
        ((RectTransform)_exit.transform).anchoredPosition = new Vector2(hasSave ? 354f : 177f, 0f);
        _logo.color = codexComplete ? new Color32(255, 207, 72, 255) : new Color32(255, 241, 221, 255);
    }

    private void ConfirmReplacement(bool show)
    {
        _menu.interactable = !show;
        _confirmation.SetActive(show);
    }

    private void Replace()
    {
        ConfirmReplacement(false);
        ReplaceRequested?.Invoke();
    }

    private void Update()
    {
        _time = (_time + Time.unscaledDeltaTime) % 2.4f;
        float angle = _time < 0.3f
            ? Mathf.Pow(_time / 0.3f, 3f)
            : Mathf.SmoothStep(1f, 0f, (_time - 0.3f) / 0.65f);
        _hammer.localRotation = _rest * Quaternion.Euler(0f, 0f, -80f * angle);
    }

    private void OnDisable()
    {
        _time = 0f;
        _hammer.localRotation = _rest;
        ConfirmReplacement(false);
    }
}
