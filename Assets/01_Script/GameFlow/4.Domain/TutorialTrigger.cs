using System;

[Flags]
public enum TutorialTrigger
{
    None = 0,
    Growth = 1,
    Storage = 2,
    Ether = 4,
    Purchase = 8,
    Discovery = 16,
    Activation = 32,
    Destruction = 64,
    DestructionBuff = 128,
    Codex = 256
}
