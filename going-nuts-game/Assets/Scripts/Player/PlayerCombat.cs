using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerCombat : MonoBehaviour
{
    public AttackHitbox hitbox;
    public Transform swingVisual;
    public float activeTime = 0.2f;
    public float cooldown = 0.35f;
    public float swingArc = 120f;

    public bool IsAttacking { get; private set; }

    public event Action Attacked;

    private PlayerHealth _health;

    void Awake()
    {
        _health = GetComponent<PlayerHealth>();
    }

    public void OnAttack(InputAction.CallbackContext context)
    {
        if (context.performed) TryAttack();
    }

    public void TryAttack()
    {
        if (IsAttacking || hitbox == null) return;
        if (_health != null && _health.IsDead) return;
        Attacked?.Invoke();
        StartCoroutine(AttackRoutine());
    }

    private IEnumerator AttackRoutine()
    {
        IsAttacking = true;
        hitbox.SetActive(true);

        float t = 0f;
        while (t < activeTime)
        {
            if (swingVisual != null)
            {
                float angle = Mathf.Lerp(-swingArc * 0.5f, swingArc * 0.5f, t / activeTime);
                swingVisual.localRotation = Quaternion.Euler(0f, angle, 0f);
            }
            t += Time.deltaTime;
            yield return null;
        }

        hitbox.SetActive(false);
        yield return new WaitForSeconds(cooldown);
        IsAttacking = false;
    }
}
