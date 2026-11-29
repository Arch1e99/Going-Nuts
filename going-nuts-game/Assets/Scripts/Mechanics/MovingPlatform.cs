using System.Collections;
using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class MovingPlatform : Switchable
{
    public Vector3 moveOffset = new Vector3(0f, 4f, 0f);
    public float speed = 2f;
    public float waitTime = 1f;
    public bool stopped = false;

    public Vector3 Velocity { get; private set; }

    public override bool IsOn => !stopped;

    private Rigidbody _rb;
    private Collider _collider;
    private Vector3 _start;

    void Awake()
    {
        _rb = GetComponent<Rigidbody>();
        _collider = GetComponent<Collider>();
        _rb.isKinematic = true;
        _rb.interpolation = RigidbodyInterpolation.Interpolate;
        _start = transform.position;
    }

    void Start()
    {
        StartCoroutine(MoveRoutine());
    }

    public override void SetState(bool on)
    {
        stopped = !on;
    }

    private IEnumerator MoveRoutine()
    {
        WaitForFixedUpdate waitStep = new WaitForFixedUpdate();
        bool toEnd = true;

        while (true)
        {
            Vector3 target = toEnd ? _start + moveOffset : _start;

            while ((_rb.position - target).sqrMagnitude > 0.00001f)
            {
                if (stopped)
                {
                    Velocity = Vector3.zero;
                    yield return waitStep;
                    continue;
                }

                Vector3 next = Vector3.MoveTowards(_rb.position, target, speed * Time.fixedDeltaTime);
                Velocity = (next - _rb.position) / Time.fixedDeltaTime;
                _rb.MovePosition(next);
                yield return waitStep;
            }

            Velocity = Vector3.zero;
            yield return new WaitForSeconds(waitTime);
            toEnd = !toEnd;
        }
    }

    void OnCollisionStay(Collision collision)
    {
        if (!collision.gameObject.CompareTag("Player")) return;

        if (collision.collider.bounds.min.y < _collider.bounds.max.y - 0.15f) return;

        if (collision.gameObject.TryGetComponent(out PlayerController player))
        {
            player.AddPlatformVelocity(Velocity);
        }
    }

    void OnDrawGizmosSelected()
    {
        Vector3 start = Application.isPlaying ? _start : transform.position;
        Gizmos.color = Color.cyan;
        Gizmos.DrawLine(start, start + moveOffset);
        Gizmos.DrawWireCube(start + moveOffset, transform.lossyScale);
    }
}
