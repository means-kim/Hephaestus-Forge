using System;
using UnityEngine;

// 처리하지 못한 예외를 분석에 알린다. UniTask의 Forget에서 난 예외도 유니티 로그로 온다.
public class AnalyticsErrorBinder : MonoBehaviour
{
    private RecordErrorUseCase _recordErrorUseCase;

    public void Initialize(RecordErrorUseCase recordErrorUseCase)
    {
        _recordErrorUseCase = recordErrorUseCase;
        Application.logMessageReceived += OnLog;
    }

    private void OnDestroy()
    {
        Application.logMessageReceived -= OnLog;
    }

    private void OnLog(string condition, string stackTrace, LogType type)
    {
        if (type != LogType.Exception)
        {
            return;
        }

        try
        {
            _recordErrorUseCase.Execute(condition, stackTrace, GetBuildType());
        }
        catch (Exception)
        {
            // 여기서 난 예외를 로그로 남기면 다시 이 함수로 돌아와 끝나지 않는다.
        }
    }

    private static string GetBuildType()
    {
        if (Application.isEditor)
        {
            return "editor";
        }

        return Debug.isDebugBuild ? "development" : "release";
    }
}
