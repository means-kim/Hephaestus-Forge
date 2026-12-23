using System.Collections.Generic;
using UnityEngine;

// 안내마다 강조할 화면을 찾는다. 아직 배치하지 않은 화면은 강조하지 않는다.
public class TutorialTargets
{
    private readonly Dictionary<string, Component> _targets;

    public TutorialTargets(Dictionary<string, Component> targets)
    {
        _targets = targets;
    }

    public RectTransform Find(string id)
    {
        _targets.TryGetValue(id, out Component target);
        return target == null ? null : target.transform as RectTransform;
    }
}
