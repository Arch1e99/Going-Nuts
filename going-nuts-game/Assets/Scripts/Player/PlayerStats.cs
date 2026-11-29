using System;
using System.Collections;
using UnityEngine;

[RequireComponent(typeof(PlayerController), typeof(PlayerHealth))]
public class PlayerStats : MonoBehaviour
{
    public int baseDamage = 1;

    public int Score { get; private set; }
    public int AttackDamage => baseDamage + _equipmentDamage;
    public float SpeedBoostRemaining => Mathf.Max(0f, _speedBoostEndTime - Time.time);

    public event Action PowerUpCollected;

    private PlayerController _controller;
    private PlayerHealth _health;
    private int _equipmentDamage;
    private float _speedBoostEndTime;
    private Coroutine _speedBoostRoutine;

    void Awake()
    {
        _controller = GetComponent<PlayerController>();
        _health = GetComponent<PlayerHealth>();
    }

    public void AddScore(int amount)
    {
        Score += amount;
    }

    public void ApplyPowerUp(PowerUpType type, float amount)
    {
        PowerUpCollected?.Invoke();
        switch (type)
        {
            case PowerUpType.MaxHealth:
                _health.IncreaseMaxHealth(Mathf.RoundToInt(amount));
                GameHUD.Message("Maks. zdrowie +" + amount);
                break;
            case PowerUpType.Damage:
                baseDamage += Mathf.RoundToInt(amount);
                GameHUD.Message("Obrazenia +" + amount);
                break;
            case PowerUpType.Speed:
                _controller.walkSpeed += amount;
                GameHUD.Message("Predkosc +" + amount);
                break;
            case PowerUpType.Jump:
                _controller.jumpForce += amount;
                GameHUD.Message("Sila skoku +" + amount);
                break;
        }
    }

    public bool UseConsumable(Item item)
    {
        switch (item.effect)
        {
            case ItemEffect.Heal:
                if (!_health.Heal(Mathf.RoundToInt(item.value)))
                {
                    GameHUD.Message("Masz pelne zdrowie");
                    return false;
                }
                GameHUD.Message("Uleczono +" + item.value + " HP");
                return true;
            case ItemEffect.Climb:
                // Going Nuts: energy bar, climb the trunk for a few seconds
                TreeClimb climb = GetComponent<TreeClimb>();
                if (climb == null) climb = gameObject.AddComponent<TreeClimb>();
                climb.Activate(item.duration);
                return true;
            case ItemEffect.SpeedBoost:
                if (_speedBoostRoutine != null) StopCoroutine(_speedBoostRoutine);
                _speedBoostRoutine = StartCoroutine(SpeedBoostRoutine(item.value, item.duration));
                return true;
            default:
                return false;
        }
    }

    public void ApplyEquipment(Item item, bool equip)
    {
        float sign = equip ? 1f : -1f;
        switch (item.effect)
        {
            case ItemEffect.DamageBonus:
                _equipmentDamage += Mathf.RoundToInt(item.value * sign);
                break;
            case ItemEffect.SpeedBonus:
                _controller.bonusSpeed += item.value * sign;
                break;
            case ItemEffect.JumpBonus:
                _controller.bonusJumpForce += item.value * sign;
                break;
        }
        GameHUD.Message((equip ? "Zalozono: " : "Zdjeto: ") + item.itemName);
    }

    private IEnumerator SpeedBoostRoutine(float multiplier, float duration)
    {
        _controller.speedMultiplier = multiplier;
        _speedBoostEndTime = Time.time + duration;
        GameHUD.Message("Przyspieszenie x" + multiplier + " na " + duration + " s");

        yield return new WaitForSeconds(duration);

        _controller.speedMultiplier = 1f;
        _speedBoostRoutine = null;
        GameHUD.Message("Przyspieszenie minelo");
    }
}
