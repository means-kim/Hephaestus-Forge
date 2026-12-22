// 서버 요청의 진행 상태. Idle이 아니면 게임 입력을 받지 않는다.
public enum RequestStatus
{
    Idle,
    Waiting,

    // 1초 넘게 응답이 없어 지연을 안내하는 중
    Delayed,

    // 자동 재시도까지 실패해 플레이어의 선택을 기다리는 중
    Failed
}
