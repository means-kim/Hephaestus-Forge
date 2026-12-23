using System;

// 정해진 시간 동안 현재 값에서 목표까지 고르게 옮긴다. 도중에 목표가 바뀌면 그 값에서 다시 시작한다.
public sealed class AudioFade
{
    private float _from = 1;
    private float _target = 1;
    private float _elapsed;

    public float Level { get; private set; } = 1;

    public void Advance(float target, float delta, float seconds)
    {
        if (target != _target)
        {
            _from = Level;
            _target = target;
            _elapsed = 0;
        }
        _elapsed = Math.Min(seconds, _elapsed + delta);
        Level = _elapsed >= seconds ? _target : _from + ((_target - _from) * _elapsed / seconds);
    }
}
