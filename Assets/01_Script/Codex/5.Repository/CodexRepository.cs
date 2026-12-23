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

    // 주기 저장과 별도로 읽음·책갈피만 보낼 때 시간과 B02 표본은 비워 둔다.
    public static CodexRepository FromPlayState(PlayStateRepository repository)
    {
        return new CodexRepository(changes => repository.SaveAsync(new PlayStateDto { Codex = changes }));
    }

    public UniTask<bool> SaveAsync(CodexProgressDto changes)
    {
        return _save == null ? UniTask.FromResult(false) : _save(changes);
    }
}
