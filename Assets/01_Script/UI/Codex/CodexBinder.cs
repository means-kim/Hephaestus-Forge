using System;
using Cysharp.Threading.Tasks;
using UnityEngine;

public class CodexBinder : MonoBehaviour
{
    [SerializeField] private CodexView _book;
    [SerializeField] private CodexPresentationView _presentation;
    private OpenCodexUseCase _open;
    private EnterCodexCategoryUseCase _enter;
    private TutorialUseCase _tutorial;
    private GetCodexViewUseCase _get;

    public void Initialize(OpenCodexUseCase open, EnterCodexCategoryUseCase enter, GetCodexViewUseCase get,
        NavigateCodexLinkUseCase navigate, TutorialUseCase tutorial, Func<string, Sprite> icon)
    {
        if (_open != null)
        {
            throw new InvalidOperationException("이미 연결된 도감입니다.");
        }
        _open = open;
        _enter = enter;
        _tutorial = tutorial;
        _presentation.ResolveIcon = icon;
        _presentation.ResolveBadgeName = get.BadgeName;
        _presentation.BindGauge(_book.GaugeSprite);
        _book.ResolveIcon = icon;
        _book.SharedCancel = true;
        _book.Bind(open, enter, get, navigate);
        _book.Opened += Opened;
        _get = get;
        _get.Resumed += OnResumed;
    }

    public UniTask ShowAsync(CodexPresentation item) => _presentation.ShowAsync(item);

    public UniTask FlushAsync() => _enter.FlushAsync();

    internal void SyncPause(bool paused, bool available)
    {
        if (_open?.IsOpen != true)
        {
            return;
        }
        _open.SyncPause(paused, available);
        if (!_open.IsOpen && _book != null)
        {
            _book.EndSession();
        }
    }

    public void UpdateHighestLevel(int highest) => _book.UpdateHighestLevel(highest);

    public bool TryDismiss()
    {
        if (_open?.IsOpen != true)
        {
            return false;
        }
        _book.Close();
        return true;
    }

    private void Opened() => _tutorial.Notify(TutorialTrigger.Codex);

    private void OnResumed()
    {
        if (_book != null)
        {
            // 이전 표지의 대기가 새 계정의 책갈피를 읽음 처리하지 않도록 열람 세션도 끝낸다.
            _book.EndSession();
        }
        if (_presentation != null && _presentation.isActiveAndEnabled)
        {
            _presentation.Stop();
        }
    }

    private void OnDestroy()
    {
        if (_get != null)
        {
            _get.Resumed -= OnResumed;
        }
        if (_book != null)
        {
            _book.Opened -= Opened;
            _book.ResolveIcon = null;
        }
        if (_presentation != null)
        {
            _presentation.ResolveIcon = null;
            _presentation.ResolveBadgeName = null;
        }
    }
}
