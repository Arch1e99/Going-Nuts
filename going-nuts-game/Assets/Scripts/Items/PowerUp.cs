using UnityEngine;

public enum PowerUpType
{
    MaxHealth,
    Damage,
    Speed,
    Jump
}

public class PowerUp : Pickup
{
    public PowerUpType type = PowerUpType.MaxHealth;
    public float amount = 1f;

    protected override bool OnCollected(GameObject player)
    {
        if (!player.TryGetComponent(out PlayerStats stats)) return false;
        stats.ApplyPowerUp(type, amount);
        return true;
    }
}
