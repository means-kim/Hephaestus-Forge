using UnityEngine;
using UnityEngine.UI;

// 창을 떠났다 돌아오면 일시정지의 결과 대기 창이 축복을 가린다. 그때만 연출을 대기 창 위로 올린다.
public sealed class BuffPlaybackLayer
{
    // 결과 대기 창(5)보다 위, 안내 화면(10)보다 아래다.
    public const int Order = 6;

    private readonly GameObject _root;
    private Canvas _canvas;
    private bool _left;
    private bool _playing;

    public BuffPlaybackLayer(GameObject root)
    {
        _root = root;
    }

    // 강화 응답을 기다리다 떠난 경우도 대기 창이 남으므로 재생 전부터 기억한다.
    public void Leave()
    {
        _left = true;
        Apply();
    }

    // 입력 잠금이 모두 풀리면 대기 창도 닫힌 것이다.
    public void Settle()
    {
        _left = false;
        Apply();
    }

    public void SetPlaying(bool playing)
    {
        _playing = playing;
        Apply();
    }

    private void Apply()
    {
        bool raised = _left && _playing;
        if (_canvas == null)
        {
            if (!raised || _root == null)
            {
                return;
            }
            _canvas = _root.AddComponent<Canvas>();
            // 글자가 깨지지 않게 상위 캔버스의 정점 채널을 따르고, 스킵 버튼의 클릭도 계속 받는다.
            _canvas.additionalShaderChannels = _canvas.rootCanvas.additionalShaderChannels;
            _root.AddComponent<GraphicRaycaster>();
        }
        _canvas.overrideSorting = raised;
        _canvas.sortingOrder = raised ? Order : 0;
    }
}
