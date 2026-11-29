using UnityEngine;

public class Coin : Pickup
{
    public int value = 1;

    protected override bool OnCollected(GameObject player)
    {
        if (!player.TryGetComponent(out PlayerStats stats)) return false;
        stats.AddScore(value);
        return true;
    }
}
