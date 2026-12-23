using System;
using UnityEngine;

// 같은 종류의 비반복 입자를 미리 배치한다. 전경만 남았을 때에는 기존 효과를 보호한다.
public sealed class GameFeelParticleView : MonoBehaviour
{
    [SerializeField] private ParticleSystem[] _pool = Array.Empty<ParticleSystem>();
    private long[] _background;
    private long _order;

    private void Awake()
    {
        _background = new long[_pool.Length];
        Clear();
    }

    public bool Emit(bool background)
    {
        if (!isActiveAndEnabled || _background == null)
        {
            return false;
        }
        int slot = -1;
        long oldest = long.MaxValue;
        for (int i = 0; i < _pool.Length; i++)
        {
            var effect = _pool[i];
            if (effect == null || !effect.gameObject.activeInHierarchy)
            {
                continue;
            }
            if (!effect.IsAlive(true))
            {
                slot = i;
                break;
            }
            if (_background[i] > 0 && _background[i] < oldest)
            {
                oldest = _background[i];
                slot = i;
            }
        }
        if (slot < 0)
        {
            return false;
        }
        _background[slot] = background ? ++_order : 0;
        _pool[slot].Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        _pool[slot].Play(true);
        return true;
    }

    private void OnDisable() => Clear();

    public void Clear()
    {
        foreach (var effect in _pool)
        {
            if (effect != null)
            {
                effect.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }
    }
}
