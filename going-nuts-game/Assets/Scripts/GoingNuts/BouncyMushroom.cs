using System.Collections;
using UnityEngine;

// Going Nuts: a mushroom cap that launches the player up when they land on it.
[RequireComponent(typeof(Collider))]
public class BouncyMushroom : MonoBehaviour
{
    public float bounceSpeed = 14f;
    public Transform squashTarget;
    public float squashAmount = 0.7f;
    public float squashTime = 0.25f;

    public static event System.Action<BouncyMushroom> Bounced;

    private float _nextBounce;
    private Collider _collider;
    private Vector3 _baseScale;
    private Coroutine _squash;

    void Awake()
    {
        _collider = GetComponent<Collider>();
        if (squashTarget != null) _baseScale = squashTarget.localScale;
    }

    void OnCollisionEnter(Collision collision) { TryBounce(collision); }
    void OnCollisionStay(Collision collision) { TryBounce(collision); }

    private void TryBounce(Collision collision)
    {
        if (Time.time < _nextBounce) return;
        Rigidbody rb = collision.rigidbody;
        if (rb == null || !collision.collider.CompareTag("Player")) return;
        if (rb.position.y < _collider.bounds.center.y) return; // only from above

        Vector3 v = rb.linearVelocity;
        rb.linearVelocity = new Vector3(v.x, bounceSpeed, v.z);
        _nextBounce = Time.time + 0.25f;
        Bounced?.Invoke(this);

        if (squashTarget != null)
        {
            if (_squash != null) StopCoroutine(_squash);
            _squash = StartCoroutine(Squash());
        }
    }

    private IEnumerator Squash()
    {
        float t = 0f;
        while (t < squashTime)
        {
            t += Time.deltaTime;
            float k = Mathf.Sin(Mathf.Clamp01(t / squashTime) * Mathf.PI);
            squashTarget.localScale = new Vector3(
                _baseScale.x * (1f + (1f - squashAmount) * 0.5f * k),
                _baseScale.y * Mathf.Lerp(1f, squashAmount, k),
                _baseScale.z * (1f + (1f - squashAmount) * 0.5f * k));
            yield return null;
        }
        squashTarget.localScale = _baseScale;
    }
}
