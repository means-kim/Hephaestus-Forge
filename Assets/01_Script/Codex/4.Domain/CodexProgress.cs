using System.Collections.Generic;
using System.Linq;

// 전송 중 새로 표시한 항목과 책갈피 이동을 이전 응답이 지우지 않게 한다.
public class CodexProgress
{
    private readonly HashSet<string> _seen = new HashSet<string>();
    private readonly HashSet<string> _confirmed = new();
    private string _confirmedCategory;
    private bool _confirmedCover;
    private string _last;
    private CodexProgressDto _pendingBookmark;
    private bool _cover;

    public bool HasChanges => _seen.Count > 0 || HasBookmark;
    private bool HasBookmark => _last != null || _cover;

    // 행동 응답은 읽음 저장보다 먼저 만들어졌어도 나중에 도착할 수 있다.
    // 실제 이어하기에서는 서버 기준으로 돌아가고 미전송 변경분만 유지한다.
    public void ResetConfirmed()
    {
        _confirmed.Clear();
        _confirmedCategory = null;
        _confirmedCover = false;
    }

    public void Overlay(CodexStateDto state)
    {
        state.LastCategory = _last ?? _confirmedCategory ?? state.LastCategory;
        state.CoverSeen |= _cover || _confirmedCover;
        foreach (var entry in state.Entries.Where(e => _seen.Contains(e.ContentId) || _confirmed.Contains(e.ContentId)))
        {
            entry.IsNew = false;
        }
    }

    public void Display(CodexStateDto state, string category)
    {
        if (state.LastCategory != category)
        {
            _last = category;
            _pendingBookmark = null;
            state.LastCategory = category;
        }

        foreach (var entry in state.Entries.Where(e => e.Category == category && e.IsNew))
        {
            _seen.Add(entry.ContentId);
            entry.IsNew = false;
        }
    }

    public void MarkCover(CodexStateDto state)
    {
        if (!state.CoverSeen)
        {
            state.CoverSeen = true;
            _cover = true;
        }
    }

    public CodexProgressDto Capture()
    {
        var changes = new CodexProgressDto { Seen = _seen.OrderBy(id => id).ToArray(), LastCategory = _last, CoverSeen = _cover };
        _pendingBookmark = changes;
        return changes;
    }

    public void Confirm(CodexProgressDto sent)
    {
        _confirmed.UnionWith(sent.Seen);
        _confirmedCover |= sent.CoverSeen;
        _seen.ExceptWith(sent.Seen);
        // ??? ??? ??? ?? ?? ????? ?? ??? ???? ? ???? ??? ???.
        if (ReferenceEquals(sent, _pendingBookmark))
        {
            _confirmedCategory = sent.LastCategory ?? _confirmedCategory;
            _last = null;
            _pendingBookmark = null;
        }

        _cover &= !sent.CoverSeen;
    }
}
