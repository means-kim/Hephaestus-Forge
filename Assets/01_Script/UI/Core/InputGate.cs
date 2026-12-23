using System.Collections.Generic;
using UnityEngine;

// 여러 화면이 같은 입력을 막을 수 있으므로 이유를 모아 두고, 막는 이유가 모두 사라졌을 때만 다시 켠다.
public class InputGate
{
    private readonly Dictionary<Behaviour, HashSet<object>> _reasons = new();

    public void Set(object reason, bool isBlocked, params Behaviour[] inputs)
    {
        foreach (Behaviour input in inputs)
        {
            if (!_reasons.TryGetValue(input, out HashSet<object> reasons))
            {
                _reasons[input] = reasons = new HashSet<object>();
            }

            if (isBlocked)
            {
                reasons.Add(reason);
            }
            else
            {
                reasons.Remove(reason);
            }

            input.enabled = reasons.Count == 0;
        }
    }
}
