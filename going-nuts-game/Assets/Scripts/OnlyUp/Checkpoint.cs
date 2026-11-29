using System.Collections;
using UnityEngine;

[RequireComponent(typeof(Collider))]
public class Checkpoint : MonoBehaviour
{
    public string zoneName = "Strefa";
    public Transform flag;
    public Renderer flagRenderer;
    public Color activeColor = new Color(0.2f, 1f, 0.3f);
    public float flagLowY = 0.6f;
    public float flagHighY = 2.4f;
    public float raiseTime = 0.8f;

    public bool IsActive { get; private set; }

    // Going Nuts: fired when any checkpoint is reached for the first time
    public static event System.Action<Checkpoint> Activated;

    void Start()
    {
        GetComponent<Collider>().isTrigger = true;
        if (flag != null) flag.localPosition = new Vector3(flag.localPosition.x, flagLowY, flag.localPosition.z);
    }

    void OnTriggerEnter(Collider other)
    {
        if (IsActive || !other.CompareTag("Player")) return;
        if (!other.TryGetComponent(out PlayerHealth health) || health.IsDead) return;

        IsActive = true;
        Activated?.Invoke(this);
        health.SetSpawnPoint(transform.position + Vector3.up * 1.2f);
        if (other.TryGetComponent(out HeightTracker tracker)) tracker.SetZone(zoneName);
        GameHUD.Message("Checkpoint: " + zoneName, 2.5f);
        StartCoroutine(RaiseFlagRoutine());
    }

    private IEnumerator RaiseFlagRoutine()
    {
        if (flagRenderer != null) flagRenderer.material.color = activeColor;
        if (flag == null) yield break;

        Vector3 start = flag.localPosition;
        Vector3 end = new Vector3(start.x, flagHighY, start.z);
        float t = 0f;
        while (t < raiseTime)
        {
            t += Time.deltaTime;
            flag.localPosition = Vector3.Lerp(start, end, Mathf.SmoothStep(0f, 1f, t / raiseTime));
            yield return null;
        }
        flag.localPosition = end;
    }
}
