using System;
using Cysharp.Threading.Tasks;

// CORE의 update_play_state가 도감 변경분까지 확정한 경우에만 true를 돌려준다.
public class CodexRepository
{
    private readonly Func<CodexProgressDto, UniTask<bool>> _save;

    public CodexRepository(Func<CodexProgressDto, UniTask<bool>> save)
    {
        _save = save;
    }

    public UniTask<bool> SaveAsync(CodexProgressDto changes)
    {
        return _save == null ? UniTask.FromResult(false) : _save(changes);
    }
}
