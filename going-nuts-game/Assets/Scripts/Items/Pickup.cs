using System.Collections;
using UnityEngine;

public abstract class Pickup : MonoBehaviour
{
    public Transform visual;
    public float spinSpeed = 120f;
    public float bobHeight = 0.15f;
    public float bobSpeed = 2.5f;
    public float collectAnimTime = 0.25f;

    // Going Nuts: lets the audio (and anything else) react to pickups
    public static event System.Action<Pickup> Collected;

    private bool _collected;
    private Vector3 _visualStart;
    private float _phase;

    protected virtual void Start()
    {
        if (visual != null) _visualStart = visual.localPosition;
        _phase = Random.value * Mathf.PI * 2f;
    }

    protected virtual void Update()
    {
        if (_collected || visual == null) return;
        visual.Rotate(Vector3.up, spinSpeed * Time.deltaTime, Space.World);
        visual.localPosition = _visualStart + Vector3.up * (Mathf.Sin(Time.time * bobSpeed + _phase) * bobHeight);
    }

    void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player")) TryCollect(other.gameObject);
    }

    void OnCollisionEnter(Collision collision)
    {
        if (collision.gameObject.CompareTag("Player")) TryCollect(collision.gameObject);
    }

    private void TryCollect(GameObject player)
    {
        if (_collected || !OnCollected(player)) return;
        _collected = true;
        Collected?.Invoke(this);

        foreach (Collider c in GetComponentsInChildren<Collider>()) c.enabled = false;
        StartCoroutine(CollectRoutine());
    }

    protected abstract bool OnCollected(GameObject player);

    private IEnumerator CollectRoutine()
    {
        Vector3 startScale = transform.localScale;
        Vector3 startPosition = transform.position;
        float t = 0f;

        while (t < collectAnimTime)
        {
            t += Time.deltaTime;
            float k = t / collectAnimTime;
            transform.localScale = Vector3.Lerp(startScale, Vector3.zero, k);
            transform.position = startPosition + Vector3.up * k;
            yield return null;
        }

        Destroy(gameObject);
    }
}
