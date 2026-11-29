using System.Collections;
using UnityEngine;

public class Destructible : MonoBehaviour, IDamageable
{
    public int maxHealth = 2;
    public int scoreValue = 1;
    public GameObject dropPrefab;
    public int debrisCount = 6;
    public float debrisLifetime = 2f;
    public float shakeTime = 0.15f;
    public float shakeStrength = 0.08f;

    public int CurrentHealth { get; private set; }

    private bool _broken;
    private Coroutine _shakeRoutine;

    void Awake()
    {
        CurrentHealth = maxHealth;
    }

    public void TakeDamage(int amount, PlayerStats source)
    {
        if (_broken) return;
        CurrentHealth = Mathf.Max(0, CurrentHealth - amount);

        if (CurrentHealth == 0)
        {
            Break(source);
        }
        else
        {
            if (_shakeRoutine != null) StopCoroutine(_shakeRoutine);
            _shakeRoutine = StartCoroutine(ShakeRoutine());
        }
    }

    private IEnumerator ShakeRoutine()
    {
        Vector3 origin = transform.position;
        float t = 0f;
        while (t < shakeTime)
        {
            t += Time.deltaTime;
            transform.position = origin + Random.insideUnitSphere * shakeStrength;
            yield return null;
        }
        transform.position = origin;
        _shakeRoutine = null;
    }

    private void Break(PlayerStats source)
    {
        _broken = true;
        if (source != null) source.AddScore(scoreValue);

        SpawnDebris();
        if (dropPrefab != null) Instantiate(dropPrefab, transform.position, Quaternion.identity);

        Destroy(gameObject);
    }

    private void SpawnDebris()
    {
        Renderer ownRenderer = GetComponentInChildren<Renderer>();
        Material material = ownRenderer != null ? ownRenderer.sharedMaterial : null;
        Vector3 size = transform.lossyScale;

        for (int i = 0; i < debrisCount; i++)
        {
            GameObject piece = GameObject.CreatePrimitive(PrimitiveType.Cube);
            piece.name = "Debris";
            piece.transform.position = transform.position + Vector3.Scale(Random.insideUnitSphere, size) * 0.35f;
            piece.transform.rotation = Random.rotation;
            piece.transform.localScale = size * 0.3f;
            if (material != null) piece.GetComponent<Renderer>().sharedMaterial = material;

            Rigidbody rb = piece.AddComponent<Rigidbody>();
            rb.mass = 0.2f;
            rb.AddExplosionForce(4f, transform.position, 2f, 0.5f, ForceMode.Impulse);

            Destroy(piece, debrisLifetime);
        }
    }
}
