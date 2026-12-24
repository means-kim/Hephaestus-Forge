using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 도움말을 읽는 동안 안내판 위에 주제 버튼을 보여 준다.
public class HelpMenuView : MonoBehaviour
{
    [SerializeField] private Topic[] _topics;
    [SerializeField] private Color _normalColor = Color.white;
    [SerializeField] private Color _selectedColor = Color.yellow;
    [SerializeField] private TMP_Text _nextLabel;

    private string _nextText;

    public void Initialize(Action<string> select)
    {
        _nextText ??= _nextLabel.text;
        foreach (Topic topic in _topics)
        {
            topic.Button.onClick.RemoveAllListeners();
            topic.Button.onClick.AddListener(() => select(topic.Id));
        }
    }

    // 자동 안내로 이미 떠 있는 주제는 건너뛴다.
    public string GetFirst(string current)
    {
        return _topics[0].Id == current ? _topics[1].Id : _topics[0].Id;
    }

    // 도움말이 아니면 null을 넘긴다. 도움말에는 다음 안내가 없으므로 버튼을 닫기로 바꾼다.
    public void Show(string help)
    {
        gameObject.SetActive(help != null);
        _nextLabel.text = help == null ? _nextText : "닫기";
        foreach (Topic topic in _topics)
        {
            topic.Label.color = topic.Id == help ? _selectedColor : _normalColor;
        }
    }

    [Serializable]
    private class Topic
    {
        public string Id;
        public Button Button;
        public TMP_Text Label;
    }
}
