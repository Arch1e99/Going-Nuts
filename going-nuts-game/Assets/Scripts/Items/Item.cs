using System;
using UnityEngine;

public enum ItemType
{
    Consumable,
    Equipment
}

public enum ItemEffect
{
    Heal,
    SpeedBoost,
    DamageBonus,
    SpeedBonus,
    JumpBonus,
    Climb       // Going Nuts: +'duration' seconds of climb stamina
}

[Serializable]
public class Item
{
    public string itemName = "Przedmiot";
    public ItemType type = ItemType.Consumable;
    public ItemEffect effect = ItemEffect.Heal;
    public float value = 1f;
    public float duration = 5f;

    public Item Clone()
    {
        return (Item)MemberwiseClone();
    }

    public string Description
    {
        get
        {
            switch (effect)
            {
                case ItemEffect.Heal: return "+" + value + " HP";
                case ItemEffect.SpeedBoost: return "predkosc x" + value + " / " + duration + " s";
                case ItemEffect.DamageBonus: return "+" + value + " obrazen";
                case ItemEffect.SpeedBonus: return "+" + value + " predkosci";
                case ItemEffect.JumpBonus: return "+" + value + " skoku";
                case ItemEffect.Climb: return "+" + duration + " с лазания";
                default: return string.Empty;
            }
        }
    }
}

public class InventoryEntry
{
    public Item item;
    public bool equipped;

    public InventoryEntry(Item item)
    {
        this.item = item;
    }
}
