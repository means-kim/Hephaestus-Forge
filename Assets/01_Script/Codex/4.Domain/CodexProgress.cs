using System.Collections.Generic;
using System.Linq;

// 전송 중 새로 표시한 항목과 책갈피 이동을 이전 응답이 지우지 않게 한다.
public class CodexProgress
{
    private readonly HashSet<string> _seen = new HashSet<string>();
    private string _last;
    private bool _cover;

    public bool HasChanges => _seen.Count > 0 || HasBookmark;
    private bool HasBookmark => _last != null || _cover;

    public void Overlay(CodexStateDto state)
    {
        state.LastCategory = _last ?? state.LastCategory;
        state.CoverSeen |= _cover;
        foreach (var entry in state.Entries.Where(e => _seen.Contains(e.ContentId)))
        {
            entry.IsNew = false;
        }
    }

    public void Display(CodexStateDto state, string category)
    {
        if (state.LastCategory != category)
        {
            _last = category;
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
        return new CodexProgressDto { Seen = _seen.OrderBy(id => id).ToArray(), LastCategory = _last, CoverSeen = _cover };
    }

    public void Confirm(CodexProgressDto sent)
    {
        _seen.ExceptWith(sent.Seen);
        if (sent.LastCategory == _last)
        {
            _last = null;
        }

        _cover &= !sent.CoverSeen;
    }
}
