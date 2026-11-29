using System.Collections;
using UnityEngine;

public class Enemy : MonoBehaviour, IDamageable
{
    public int maxHealth = 3;
    public int scoreValue = 5;
    public GameObject dropPrefab;
    public Color hitColor = Color.white;
    public float hitFlashTime = 0.12f;
    public float deathTime = 0.35f;

    public int CurrentHealth { get; private set; }

    private Renderer[] _renderers;
    private Color[] _baseColors;
    private bool _dying;

    void Awake()
    {
        CurrentHealth = maxHealth;
        _renderers = GetComponentsInChildren<Renderer>();
        _baseColors = new Color[_renderers.Length];
        for (int i = 0; i < _renderers.Length; i++) _baseColors[i] = _renderers[i].material.color;
    }

    public void TakeDamage(int amount, PlayerStats source)
    {
        if (_dying) return;

        CurrentHealth = Mathf.Max(0, CurrentHealth - amount);

        if (CurrentHealth == 0)
        {
            StartCoroutine(DeathRoutine(source));
        }
        else
        {
            StartCoroutine(HitFlashRoutine());
        }
    }

    private IEnumerator HitFlashRoutine()
    {
        SetColor(hitColor);
        yield return new WaitForSeconds(hitFlashTime);
        if (!_dying) RestoreColors();
    }

    private IEnumerator DeathRoutine(PlayerStats source)
    {
        _dying = true;
        SetColor(hitColor);

        foreach (Collider c in GetComponentsInChildren<Collider>()) c.enabled = false;
        EnemyPatrol patrol = GetComponent<EnemyPatrol>();
        if (patrol != null) patrol.StopPatrol();

        if (source != null) source.AddScore(scoreValue);
        GameHUD.Message("Pokonano przeciwnika! +" + scoreValue + " pkt");

        Vector3 startScale = transform.localScale;
        float t = 0f;
        while (t < deathTime)
        {
            t += Time.deltaTime;
            transform.localScale = Vector3.Lerp(startScale, Vector3.zero, t / deathTime);
            yield return null;
        }

        if (dropPrefab != null) Instantiate(dropPrefab, transform.position, Quaternion.identity);
        Destroy(gameObject);
    }

    private void SetColor(Color color)
    {
        foreach (Renderer r in _renderers) r.material.color = color;
    }

    private void RestoreColors()
    {
        for (int i = 0; i < _renderers.Length; i++) _renderers[i].material.color = _baseColors[i];
    }

    void OnGUI()
    {
        if (_dying || CurrentHealth == maxHealth) return;
        Camera cam = Camera.main;
        if (cam == null) return;

        Vector3 screen = cam.WorldToScreenPoint(transform.position + Vector3.up * 1.4f);
        if (screen.z <= 0f) return;
        GUI.Label(new Rect(screen.x - 30f, Screen.height - screen.y - 10f, 60f, 20f), "HP " + CurrentHealth + "/" + maxHealth);
    }
}
