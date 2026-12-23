using UnityEngine;

// 튜토리얼 안내의 표시와 완료, 건너뛰기, 다시 연 도움말을 분석에 알린다.
// 안내 화면은 지금 보이는 단계를 공개하지 않으므로 같은 이력을 같은 대기열에 넣어 따라간다.
public class AnalyticsTutorialBinder : MonoBehaviour
{
    private TutorialDisplayQueue _queue = new();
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
        tutorialUseCase.Bind(
            (completed, isSkipped) => _queue.Load(completed, isSkipped), ids => _queue.Enqueue(ids), CompleteFirst);
        _tutorialView.Completed += Complete;
        _tutorialView.Skipped += Skip;
        _tutorialView.HelpOpened += _recordTutorialUseCase.OpenHelp;
        _leaveRunUseCase.Left += Clear;
    }

    // 한 프레임 안에서 이력을 다시 읽어도 마지막에 보이는 안내만 알린다.
    private void Update()
    {
        _recordTutorialUseCase?.Show(_queue.Current);
    }

    private void OnDestroy()
    {
        if (_recordTutorialUseCase == null)
        {
            return;
        }

        _tutorialView.Completed -= Complete;
        _tutorialView.Skipped -= Skip;
        _tutorialView.HelpOpened -= _recordTutorialUseCase.OpenHelp;
        _leaveRunUseCase.Left -= Clear;
    }

    private void CompleteFirst()
    {
        _recordTutorialUseCase.Complete(_queue.Current);
        _queue.Close(true);
    }

    private void Complete(string stepId)
    {
        _recordTutorialUseCase.Complete(stepId);
        _queue.Close(false);
    }

    private void Skip()
    {
        _recordTutorialUseCase.Skip();
        _queue.Skip();
    }

    // 다른 계정으로 들어와도 이전 계정의 안내가 남지 않게 한다.
    private void Clear()
    {
        _queue = new TutorialDisplayQueue();
    }
}
