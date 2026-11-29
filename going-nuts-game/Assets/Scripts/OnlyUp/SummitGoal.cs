using System.Collections;
using Unity.Cinemachine;
using UnityEngine;

[RequireComponent(typeof(Collider))]
public class SummitGoal : MonoBehaviour
{
    public Transform trophy;
    public CinemachineCamera summitCamera;
    public float cameraTime = 5f;
    public float trophySpinSpeed = 90f;
    public int scoreBonus = 50;

    // Going Nuts: fired when the summit is reached
    public static event System.Action Reached;

    private bool _reached;

    void Start()
    {
        GetComponent<Collider>().isTrigger = true;
        if (summitCamera != null) summitCamera.Priority = 0;
    }

    void Update()
    {
        if (trophy != null) trophy.Rotate(Vector3.up, trophySpinSpeed * Time.deltaTime, Space.World);
    }

    void OnTriggerEnter(Collider other)
    {
        if (_reached || !other.CompareTag("Player")) return;
        _reached = true;
        Reached?.Invoke();

        if (other.TryGetComponent(out HeightTracker tracker)) tracker.ReachSummit();
        if (other.TryGetComponent(out PlayerStats stats)) stats.AddScore(scoreBonus);
        if (other.TryGetComponent(out PlayerHealth health)) health.SetSpawnPoint(transform.position + Vector3.up * 1.2f);

        GameHUD.Message("Gratulacje! Zdobyles szczyt! +" + scoreBonus + " pkt", 5f);
        CameraDirector.Focus(summitCamera, cameraTime);
        StartCoroutine(CelebrateRoutine());
    }

    private IEnumerator CelebrateRoutine()
    {
        if (trophy == null) yield break;
        float baseSpeed = trophySpinSpeed;
        Vector3 baseScale = trophy.localScale;
        trophySpinSpeed = baseSpeed * 6f;

        float t = 0f;
        while (t < 1.5f)
        {
            t += Time.deltaTime;
            trophy.localScale = baseScale * (1f + 0.3f * Mathf.Sin(t * Mathf.PI / 1.5f));
            yield return null;
        }

        trophy.localScale = baseScale;
        trophySpinSpeed = baseSpeed;
    }
}
