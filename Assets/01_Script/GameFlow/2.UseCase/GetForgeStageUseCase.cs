using System;
using UnityEngine;

// 대장간 단계가 정해지거나 오르면 이 회차 버전의 연출 번호로 알린다.
public class GetForgeStageUseCase
{
    private readonly MasterDataManager _masterDataManager;
    private BalanceRuleSet _balance;
    private ForgeStageRuleSet _rules = ForgeStageRuleSet.Default;

    // 기획 데이터를 연결하지 않으면 단계 번호를 그대로 쓴다.
    public GetForgeStageUseCase(RunStateManager runStateManager, MasterDataManager masterDataManager = null)
    {
        _masterDataManager = masterDataManager;
        runStateManager.ForgeStageChanged += Notify;
    }

    // 연출 번호와 성장 연출 여부. 새 게임과 이어하기에서는 연출하지 않는다.
    public event Action<int, bool> Changed;

    private void Notify(int stage, bool isRaised)
    {
        ReadRules();
        Changed?.Invoke(_rules.GetPresentation(stage), isRaised);
    }

    // 회차의 밸런스 버전이 바뀔 때만 다시 읽는다.
    private void ReadRules()
    {
        BalanceRuleSet balance = _masterDataManager?.Rules;
        if (_balance == balance)
        {
            return;
        }
        _balance = balance;
        _rules = ForgeStageRuleSet.Read(balance);
        if (_rules.Error != null)
        {
            Debug.LogWarning(_rules.Error);
        }
    }
}
