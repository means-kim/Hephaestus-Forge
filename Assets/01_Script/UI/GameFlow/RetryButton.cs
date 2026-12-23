using UnityEngine.EventSystems;
using UnityEngine.UI;

public class RetryButton : Button
{
    public override void OnSubmit(BaseEventData eventData)
    {
        // Space 등 Submit 입력은 재도전으로 처리하지 않는다.
    }
}
