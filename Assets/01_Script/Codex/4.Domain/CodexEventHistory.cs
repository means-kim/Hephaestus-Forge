using System;
using System.Collections.Generic;
using System.Linq;

// 최초 등록과 완성은 계정별로 한 번만 발생한다. 조회 복원 시에는 연출하지 않는다.
public class CodexEventHistory
{
    private readonly HashSet<string> _registered = new HashSet<string>();
    private readonly HashSet<string> _categories = new HashSet<string>();
    private bool _complete;

    public void Resume(CodexStateDto snapshot)
    {
        // 전체 복원은 로그인한 계정의 확정 이력으로 교체한다.
        _registered.Clear();
        _categories.Clear();
        _complete = snapshot.Growth.IsComplete;
        _registered.UnionWith(snapshot.Entries.Where(e => e.Status == "registered").Select(e => e.ContentId));
        _categories.UnionWith(snapshot.Growth.CompletedCategories ?? Array.Empty<string>());
    }

    public CodexPresentation Take(CodexEventDto[] events, CodexConfigDto config, CodexGrowthDto growth)
    {
        var ids = events.SelectMany(e => e.RegisteredIds ?? Array.Empty<string>()).Where(_registered.Add).ToArray();
        var categories = events.SelectMany(e => e.CompletedCategories ?? Array.Empty<string>()).Where(_categories.Add).ToArray();
        bool complete = !_complete && events.Any(e => e.IsComplete);
        _complete |= complete;
        bool empty = ids.Length == 0 && categories.Length == 0;
        if (empty && !complete)
        {
            return null;
        }

        float seconds = categories.Length > 0 ? config.CategorySeconds : config.RegistrationSeconds;
        var presentation = new CodexPresentation
        {
            RegisteredIds = ids,
            Categories = categories,
            Complete = complete,
            Seconds = complete ? config.CompleteSeconds : seconds,
            Growth = growth
        };
        presentation.DescribeCompletion(config);
        return presentation;
    }
}
