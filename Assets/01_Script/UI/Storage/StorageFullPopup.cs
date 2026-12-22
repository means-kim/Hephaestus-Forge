using System;
using UnityEngine;
using UnityEngine.UI;

public class StorageFullPopup : MonoBehaviour
{
    [SerializeField] private Button _swap;
    [SerializeField] private Button _sellAndStore;
    [SerializeField] private Button _cancel;

    public void Initialize(Action swap, Action sellAndStore, Action cancel)
    {
        _swap.onClick.AddListener(() => swap());
        _sellAndStore.onClick.AddListener(() => sellAndStore());
        _cancel.onClick.AddListener(() => cancel());
    }

    public void Render(bool selected)
    {
        _swap.interactable = selected;
        _sellAndStore.interactable = selected;
    }
}
