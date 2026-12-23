using System;

// 한 번에 울릴 단발 환경음. 서로 다른 소리는 겹칠 수 있다.
[Flags]
public enum ForgeCue
{
    None = 0,
    Ember = 1,
    Cool = 2,
    Chain = 4
}
