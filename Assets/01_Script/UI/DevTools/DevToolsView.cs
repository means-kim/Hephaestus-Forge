#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Linq;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;

public sealed class DevToolsView : MonoBehaviour
{
    private Button _launcher;
    private Button _reset;
    private DevToolsUseCase _tools;
    private string[] _labels;
    private int _selected;
    private bool _confirm;
    private string _value = "";
    private Vector2 _scroll;
    private Vector2 _panel;

    // 열기 버튼은 게임 화면, 초기화 버튼은 타이틀에 둔다. 두 버튼 모두 EventSystem이 클릭을 소비한다.
    public void Initialize(DevToolsUseCase tools, Button launcher, Button reset)
    {
        Disconnect();
        _launcher = launcher;
        _reset = reset;
        _launcher.onClick.AddListener(Open);
        _reset.onClick.AddListener(RequestReset);
        _tools = tools;
        _labels = tools.Commands.Select(command => command.Label).ToArray();
        Update();
    }

    private void Open()
    {
        if (!isActiveAndEnabled)
        {
            return;
        }
        _selected = 0;
        _value = "";
        _confirm = false;
        _tools.Open();
    }

    private void RequestReset()
    {
        if (isActiveAndEnabled)
        {
            ExecuteAsync(true).Forget();
        }
    }

    private void Disconnect()
    {
        _tools?.Close();
        if (_launcher != null)
        {
            _launcher.onClick.RemoveListener(Open);
        }
        if (_reset != null)
        {
            _reset.onClick.RemoveListener(RequestReset);
        }
    }

    private void OnDisable() => _tools?.Close();
    private void OnDestroy() => Disconnect();

    private void Update()
    {
        if (_tools == null)
        {
            return;
        }
        _tools.RefreshSession();
        _launcher.gameObject.SetActive(_tools.Available && !_tools.Opened);
        _reset.gameObject.SetActive(_tools.IsDeveloper && !_tools.Available);
    }

    private void OnGUI()
    {
        if (_tools == null || !_tools.Opened)
        {
            return;
        }
        GUILayout.BeginArea(new Rect(8, 8, Mathf.Min(680, Screen.width - 16), Screen.height - 16), GUI.skin.box);
        _panel = GUILayout.BeginScrollView(_panel);
        bool enabled = GUI.enabled;
        GUI.enabled = enabled && !_tools.Busy;
        if (GUILayout.Button("닫기"))
        {
            _tools.Close();
        }
        GUILayout.Label("개발자 전용 · 조작한 회차 전체는 일반 분석에서 제외됩니다.");
        int selected = GUILayout.SelectionGrid(_selected, _labels, 3);
        if (_selected != selected)
        {
            _selected = selected;
            _value = "";
            _confirm = false;
        }
        var command = _tools.Commands[_selected];
        if (command.Hint != null)
        {
            GUILayout.Label(command.Hint);
            string value = GUILayout.TextField(_value, 32);
            if (value != _value)
            {
                _value = value;
                _confirm = false;
            }
            GUI.enabled &= !string.IsNullOrWhiteSpace(_value);
        }
        if (_confirm)
        {
            GUILayout.Label("실제 저장을 변경합니다. 계정 진행과 도감 기록에도 영향을 줄 수 있습니다.");
        }
        if (GUILayout.Button(_confirm ? "저장 변경 확정" : command.Label))
        {
            if (command.IsQuery || _confirm)
            {
                _confirm = false;
                _scroll = Vector2.zero;
                ExecuteAsync().Forget();
            }
            else
            {
                _confirm = true;
            }
        }
        GUI.enabled = enabled;
        _scroll = GUILayout.BeginScrollView(_scroll, GUILayout.Height(300));
        GUILayout.TextArea(_tools.Output);
        GUILayout.EndScrollView();
        GUILayout.EndScrollView();
        GUILayout.EndArea();
    }

    private async UniTaskVoid ExecuteAsync(bool reset = false)
    {
        try
        {
            await (reset ? _tools.RequestResetAsync() : _tools.ExecuteAsync(_selected, _value));
        }
        catch (Exception ex) when (ex is AuthFailureException or RequestAbandonedException)
        {
            _tools.Close();
        }
    }
}
#endif
