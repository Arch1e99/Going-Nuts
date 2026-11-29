using UnityEngine;

public class DamageOnContact : MonoBehaviour
{
    public int damage = 1;

    void OnCollisionEnter(Collision collision) => TryDamage(collision.gameObject);

    void OnCollisionStay(Collision collision) => TryDamage(collision.gameObject);

    void OnTriggerEnter(Collider other) => TryDamage(other.gameObject);

    void OnTriggerStay(Collider other) => TryDamage(other.gameObject);

    private void TryDamage(GameObject other)
    {
        if (!enabled || !other.CompareTag("Player")) return;

        if (other.TryGetComponent(out PlayerHealth health))
        {
            health.TakeDamage(damage, transform.position);
        }
    }
}
