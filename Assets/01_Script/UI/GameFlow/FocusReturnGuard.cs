using UnityEngine.InputSystem;

// 브라우저는 창을 다시 고르는 클릭도 게임에 넘긴다. 그 입력이 복귀한 화면의 버튼을 누르지 않게 한다.
public class FocusReturnGuard
{
    // 복귀 입력은 복귀 직후 프레임에 들어온다. 한 프레임 늦게 오는 경우까지 막는다.
    private const int Frames = 2;

    private int _remaining;

    public bool IsBlocking => _remaining > 0;

    public void Return() => _remaining = Frames;

    // 버튼은 뗄 때 눌리므로 복귀 클릭을 뗀 프레임까지 막는다. 클릭 처리가 끝난 LateUpdate에서 부른다.
    public void Tick()
    {
        if (IsBlocking)
        {
            Tick(Pointer.current?.press.isPressed == true);
        }
    }

    public void Tick(bool isHeld)
    {
        if (IsBlocking)
        {
            _remaining = isHeld ? 1 : _remaining - 1;
        }
    }
}
