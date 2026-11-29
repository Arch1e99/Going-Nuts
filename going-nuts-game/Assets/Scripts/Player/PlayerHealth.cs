using System;
using System.Collections;
using UnityEngine;

[RequireComponent(typeof(PlayerController))]
public class PlayerHealth : MonoBehaviour
{
    public int maxHealth = 5;
    public float invulnerabilityTime = 1.0f;
    public float blinkInterval = 0.1f;

    [Header("Odrzut po trafieniu")]
    public float knockbackHorizontal = 6.0f;
    public float knockbackVertical = 4.0f;
    public float knockbackControlLock = 0.25f;

    [Header("Smierc / odrodzenie")]
    public float respawnDelay = 1.5f;
    public float fallDeathY = -15f;

    public int CurrentHealth { get; private set; }
    public bool IsDead { get; private set; }
    public bool IsInvulnerable { get; private set; }

    public event Action Damaged;
    public event Action Died;
    public event Action Respawned;

    private PlayerController _controller;
    private Rigidbody _rb;
    private Renderer[] _renderers;
    private Vector3 _spawnPoint;
    private Coroutine _invulnerabilityRoutine;

    void Awake()
    {
        _controller = GetComponent<PlayerController>();
        _rb = GetComponent<Rigidbody>();
        CurrentHealth = maxHealth;
    }

    void Start()
    {
        _spawnPoint = transform.position;
        Transform body = _controller.body != null ? _controller.body : transform;
        _renderers = body.GetComponentsInChildren<Renderer>();
    }

    void Update()
    {
        if (!IsDead && transform.position.y < fallDeathY)
        {
            SetHealth(0);
        }
    }

    public void SetHealth(int value)
    {
        if (IsDead) return;
        CurrentHealth = Mathf.Clamp(value, 0, maxHealth);
        if (CurrentHealth == 0)
        {
            IsDead = true;
            Died?.Invoke();
            StartCoroutine(DeathRoutine());
        }
    }

    public void TakeDamage(int amount, Vector3 sourcePosition)
    {
        if (IsDead || IsInvulnerable || amount <= 0) return;

        SetHealth(CurrentHealth - amount);
        GameHUD.Message("-" + amount + " HP", 0.8f);

        Vector3 away = transform.position - sourcePosition;
        away.y = 0f;
        if (away.sqrMagnitude < 0.01f) away = -transform.forward;
        _controller.ApplyKnockback(away.normalized * knockbackHorizontal + Vector3.up * knockbackVertical, knockbackControlLock);

        if (!IsDead)
        {
            Damaged?.Invoke();
            StartInvulnerability();
        }
    }

    public void TakeFallDamage(int amount)
    {
        if (IsDead || amount <= 0) return;
        SetHealth(CurrentHealth - amount);
        if (!IsDead)
        {
            Damaged?.Invoke();
            StartInvulnerability();
        }
    }

    public void SetSpawnPoint(Vector3 position)
    {
        _spawnPoint = position;
    }

    public bool Heal(int amount)
    {
        if (IsDead || CurrentHealth >= maxHealth) return false;
        SetHealth(CurrentHealth + amount);
        return true;
    }

    public void IncreaseMaxHealth(int amount)
    {
        maxHealth += amount;
        CurrentHealth += amount;
    }

    private void StartInvulnerability()
    {
        if (_invulnerabilityRoutine != null) StopCoroutine(_invulnerabilityRoutine);
        _invulnerabilityRoutine = StartCoroutine(InvulnerabilityRoutine());
    }

    private IEnumerator InvulnerabilityRoutine()
    {
        IsInvulnerable = true;
        float endTime = Time.time + invulnerabilityTime;
        bool visible = true;

        while (Time.time < endTime)
        {
            visible = !visible;
            SetRenderersVisible(visible);
            yield return new WaitForSeconds(blinkInterval);
        }

        SetRenderersVisible(true);
        IsInvulnerable = false;
        _invulnerabilityRoutine = null;
    }

    private IEnumerator DeathRoutine()
    {
        _controller.enabled = false;
        _rb.linearVelocity = Vector3.zero;
        GameHUD.Message("Zginales! Odrodzenie...", respawnDelay);

        yield return new WaitForSeconds(respawnDelay);

        _controller.Teleport(_spawnPoint);
        CurrentHealth = maxHealth;
        _controller.enabled = true;
        IsDead = false;
        Respawned?.Invoke();
        StartInvulnerability();
    }

    private void SetRenderersVisible(bool visible)
    {
        if (_renderers == null) return;
        foreach (Renderer r in _renderers)
        {
            if (r != null) r.enabled = visible;
        }
    }
}
