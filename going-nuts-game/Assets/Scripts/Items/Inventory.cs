using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(PlayerStats))]
public class Inventory : MonoBehaviour
{
    public int capacity = 6;

    public IReadOnlyList<InventoryEntry> Entries => _entries;
    public int SelectedIndex { get; private set; }

    public event Action ItemAdded;

    private readonly List<InventoryEntry> _entries = new List<InventoryEntry>();
    private PlayerStats _stats;

    void Awake()
    {
        _stats = GetComponent<PlayerStats>();
    }

    public bool AddItem(Item item)
    {
        if (_entries.Count >= capacity)
        {
            GameHUD.Message("Ekwipunek pelny!");
            return false;
        }

        _entries.Add(new InventoryEntry(item));
        if (_entries.Count == 1) SelectedIndex = 0;
        GameHUD.Message("Zdobyto: " + item.itemName);
        ItemAdded?.Invoke();
        return true;
    }

    public void SelectNext()
    {
        if (_entries.Count == 0) return;
        SelectedIndex = (SelectedIndex + 1) % _entries.Count;
    }

    public void SelectPrevious()
    {
        if (_entries.Count == 0) return;
        SelectedIndex = (SelectedIndex - 1 + _entries.Count) % _entries.Count;
    }

    public void UseSelected()
    {
        if (_entries.Count == 0)
        {
            GameHUD.Message("Ekwipunek jest pusty");
            return;
        }

        InventoryEntry entry = _entries[SelectedIndex];

        if (entry.item.type == ItemType.Equipment)
        {
            entry.equipped = !entry.equipped;
            _stats.ApplyEquipment(entry.item, entry.equipped);
            return;
        }

        if (_stats.UseConsumable(entry.item))
        {
            _entries.RemoveAt(SelectedIndex);
            if (SelectedIndex >= _entries.Count) SelectedIndex = Mathf.Max(0, _entries.Count - 1);
        }
    }

    public void OnNext(InputAction.CallbackContext context)
    {
        if (context.performed) SelectNext();
    }

    public void OnPrevious(InputAction.CallbackContext context)
    {
        if (context.performed) SelectPrevious();
    }

    public void OnUseItem(InputAction.CallbackContext context)
    {
        if (context.performed) UseSelected();
    }
}
