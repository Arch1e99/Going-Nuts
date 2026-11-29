using UnityEngine;

public class ItemPickup : Pickup
{
    public Item item = new Item();

    protected override bool OnCollected(GameObject player)
    {
        if (!player.TryGetComponent(out Inventory inventory)) return false;
        return inventory.AddItem(item.Clone());
    }
}
