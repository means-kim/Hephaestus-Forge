// 서버의 확정 응답을 받지 못한 이유
public enum RequestFailure
{
    // 네트워크 끊김, 시간 초과, 서버 장애. 같은 요청을 다시 보내면 성공할 수 있다.
    Transient,

    // 토큰이 만료됐거나 올바르지 않다.
    Unauthorized,

    // 다시 보내도 같은 결과일 가능성이 높은 오류
    Unexpected
}
