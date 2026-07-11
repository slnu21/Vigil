namespace Vigil.Sessions;

/// <summary>
/// A session's current state. The numeric value is also the sort rank — lower sorts first,
/// so the sessions that need the user surface at the top of the board.
/// </summary>
public enum SessionStatus
{
    AwaitingPermission = 0,   // 도구 실행 허가 필요
    AwaitingInput = 1,        // 턴 종료, 내 응답 대기
    Working = 2,              // 도구 실행 중
    Idle = 3,                 // 대기
    Dead = 4,                 // 소유 프로세스 소멸(회수 대기)
}
