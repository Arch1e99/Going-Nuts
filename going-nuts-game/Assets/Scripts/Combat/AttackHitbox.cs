using System.Collections.Generic;
using UnityEngine;

public interface IDamageable
{
    void TakeDamage(int amount, PlayerStats source);
}

[RequireComponent(typeof(Collider))]
public class AttackHitbox : MonoBehaviour
{
    public PlayerStats stats;
    public Renderer swingRenderer;

    private Collider _collider;
    private readonly HashSet<IDamageable> _hitThisSwing = new HashSet<IDamageable>();

    void Awake()
    {
        _collider = GetComponent<Collider>();
        _collider.isTrigger = true;
    }

    void Start()
    {
        _collider.enabled = false;
        if (swingRenderer != null) swingRenderer.enabled = false;
    }

    public void SetActive(bool active)
    {
        _hitThisSwing.Clear();
        _collider.enabled = active;
        if (swingRenderer != null) swingRenderer.enabled = active;
    }

    void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("Enemy") && !other.CompareTag("Destructible")) return;

        IDamageable target = other.GetComponentInParent<IDamageable>();
        if (target == null || !_hitThisSwing.Add(target)) return;

        target.TakeDamage(stats != null ? stats.AttackDamage : 1, stats);
    }
}
