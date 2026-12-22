// 강화 입력을 받지 않는 이유
public enum EnhanceBlock
{
    None,
    // 요청, 연출, 대기, 다른 창 때문에 막혔거나 강화할 장비가 없다. 입력을 버린다.
    Unavailable,
    InsufficientGold
}
