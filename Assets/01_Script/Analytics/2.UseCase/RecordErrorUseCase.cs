using System;
using System.Collections.Generic;

// 처리하지 못한 예외를 game_error로 남긴다. 예외 형식과 기능, 그때의 게임 상태만 보내고 문구와 호출 스택은 버린다.
public class RecordErrorUseCase
{
    // 매 프레임 되풀이되는 오류를 한 건으로 본다. 이 시간 넘게 멈췄다가 다시 나면 새 오류다.
    private const double RepeatMs = 10000;

    private readonly AnalyticsEventManager _eventManager;
    private readonly AnalyticsConsentManager _consentManager;
    private readonly RunManager _runManager;
    private readonly EquipmentManager _equipmentManager;
    private readonly RequestStatusManager _requestStatusManager;
    private readonly Func<double> _getNowMs;

    // 회차, 기능, 예외 형식별로 마지막에 난 시각
    private readonly Dictionary<(string, string, string), double> _lastMs = new();

    public RecordErrorUseCase(
        AnalyticsEventManager eventManager, AnalyticsConsentManager consentManager, RunManager runManager,
        EquipmentManager equipmentManager, RequestStatusManager requestStatusManager, Func<double> getNowMs)
    {
        _eventManager = eventManager;
        _consentManager = consentManager;
        _runManager = runManager;
        _equipmentManager = equipmentManager;
        _requestStatusManager = requestStatusManager;
        _getNowMs = getNowMs;
        _consentManager.Changed += _lastMs.Clear;
    }

    public void Execute(string condition, string stackTrace, string buildType)
    {
        if (!_consentManager.IsCollecting || AnalyticsErrorReader.IsExpected(condition, stackTrace))
        {
            return;
        }

        string system = AnalyticsErrorReader.ReadSystem(stackTrace);
        string type = AnalyticsErrorReader.ReadType(condition);
        // 분석 전송의 오류를 남기면 그 기록을 보내다가 다시 오류가 날 수 있다.
        if (system == AnalyticsErrorReader.AnalyticsSystem || IsRepeated(system, type))
        {
            return;
        }

        var data = new AnalyticsEventDataDto
        {
            ErrorSystem = system,
            ErrorType = type,
            GameState = _runManager.IsPlaying ? "playing" : "outside_run",
            CurrentLevel = _runManager.IsPlaying ? _equipmentManager.Active?.CurrentLevel : null,
            NetworkState = _requestStatusManager.Status.ToString().ToLowerInvariant(),
            PreviousAction = _eventManager.LastAction,
            BuildType = buildType
        };
        _eventManager.Record(AnalyticsEventType.GameError, null, data, null);
    }

    private bool IsRepeated(string system, string type)
    {
        (string, string, string) key = (_runManager.IsPlaying ? _runManager.Run.RunId : null, system, type);
        double nowMs = _getNowMs();
        bool isRepeated = _lastMs.TryGetValue(key, out double lastMs) && nowMs - lastMs < RepeatMs;
        _lastMs[key] = nowMs;
        return isRepeated;
    }
}
