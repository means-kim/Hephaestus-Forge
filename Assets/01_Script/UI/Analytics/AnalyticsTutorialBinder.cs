using UnityEngine;

// 튜토리얼 안내의 표시와 완료, 건너뛰기, 다시 연 도움말을 분석에 알린다.
public class AnalyticsTutorialBinder : MonoBehaviour
{
    private TutorialUseCase _tutorialUseCase;
    private RecordTutorialUseCase _recordTutorialUseCase;
    private TutorialView _tutorialView;
    private LeaveRunUseCase _leaveRunUseCase;

    public void Initialize(
        RecordTutorialUseCase recordTutorialUseCase, TutorialUseCase tutorialUseCase, TutorialView tutorialView,
        LeaveRunUseCase leaveRunUseCase)
    {
        _recordTutorialUseCase = recordTutorialUseCase;
        _tutorialView = tutorialView;
        _leaveRunUseCase = leaveRunUseCase;
        _tutorialUseCase = tutorialUseCase;
        _tutorialUseCase.Bind(null, null, CompleteFirst);
        _tutorialView.Completed += _recordTutorialUseCase.Complete;
        _tutorialView.Skipped += _recordTutorialUseCase.Skip;
        _tutorialView.HelpOpened += _recordTutorialUseCase.OpenHelp;
        _leaveRunUseCase.Left += Clear;
    }

    // 최종 강화 대기 전에는 이력에 남은 T14가 숨겨지므로 화면에서 직접 읽는다.
    private void Update()
    {
        _recordTutorialUseCase?.Show(_tutorialView.Current);
    }

    private void OnDestroy()
    {
        if (_recordTutorialUseCase == null)
        {
            return;
        }

        _tutorialUseCase.Unbind(null, null, CompleteFirst);
        _tutorialView.Completed -= _recordTutorialUseCase.Complete;
        _tutorialView.Skipped -= _recordTutorialUseCase.Skip;
        _tutorialView.HelpOpened -= _recordTutorialUseCase.OpenHelp;
        _leaveRunUseCase.Left -= Clear;
    }

    private void CompleteFirst()
    {
        // 화면이 첫 강화 성공을 먼저 받으면 이미 다음 단계가 보인다.
        _recordTutorialUseCase.Complete("T01");
    }

    private void Clear()
    {
        _recordTutorialUseCase.Show(null);
    }
}
