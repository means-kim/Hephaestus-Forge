using System;
using System.Collections.Generic;
using System.Text.Json;
using Cysharp.Threading.Tasks;

public class RelicManager
{
    // 전체 상태를 다시 받기 전에도 로그아웃과 회차 전환을 감지한다.
    public Func<(string SessionId, string RunId)> RequestContext { private get; set; }

    private readonly MasterDataManager _master;
    private readonly GameRequestManager _requests;
    private readonly RequestStatusManager _status;
    private UserRelicDto[] _items = Array.Empty<UserRelicDto>();

    public JsonElement EnhancePreview { get; private set; }

    public event Action Moved;

    public RelicManager(MasterDataManager master, GameRequestManager requests, RequestStatusManager status)
    {
        _master = master;
        _requests = requests;
        _status = status;
    }

    public void Apply(RelicChangesDto changes)
    {
        if (changes?.Relics == null)
        {
            throw new JsonException("유물 상태가 없습니다.");
        }

        _items = changes.Relics;
        EnhancePreview = changes.Enhance;
    }

    public async UniTask<RpcResponseDto<MoveRelicResponseDto>> MoveAsync(int from, int to)
    {
        if (_status.IsInputLocked || !GetSlots().CanMove(from, to))
        {
            return null;
        }

        var original = _items;
        var context = RequestContext?.Invoke();
        var response = await SendMoveAsync(from, to);
        if (context != RequestContext?.Invoke())
        {
            return null;
        }
        if (response?.Success == true)
        {
            // 이동을 기다리는 동안 교체나 이어하기로 복원한 배치와 미리보기를 유지한다.
            if (_items != original)
            {
                return null;
            }
            Apply(response.StateChanges.Deserialize<RelicChangesDto>());
            Moved?.Invoke();
        }

        return response;
    }

    protected virtual UniTask<RpcResponseDto<MoveRelicResponseDto>> SendMoveAsync(int from, int to)
    {
        var payload = new Dictionary<string, int> { { "from_slot", from }, { "to_slot", to } };
        return _requests.SendAsync<MoveRelicResponseDto>("move_relic", payload);
    }

    public RelicDto GetRelic(int number)
    {
        return _master.Rules.Get<RelicDto>("relic", "relics", number);
    }

    public RelicGradeDto GetGrade(int number)
    {
        return _master.Rules.Get<RelicGradeDto>("relic", "relic_grades", number);
    }

    public RelicSlots GetSlots()
    {
        return new RelicSlots(_items, _master.Rules);
    }

    public string[] GetEquippedIds()
    {
        return Array.ConvertAll(_items, item => item.RelicId);
    }

    // 강화로 사용 횟수가 늘거나 유물이 사라지면 교체 반환액이 달라질 수 있다.
    internal (int Count, int Consumed) GetUsage()
    {
        int consumed = 0;
        foreach (var item in _items)
        {
            consumed += item.ConsumedUses;
        }
        return (_items.Length, consumed);
    }
}
