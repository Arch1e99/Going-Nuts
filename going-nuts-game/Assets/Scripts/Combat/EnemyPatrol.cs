using System.Collections;
using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class EnemyPatrol : MonoBehaviour
{
    public Vector3 patrolOffset = new Vector3(0f, 0f, 5f);
    public float speed = 2f;
    public float waitTime = 1f;
    public float turnSpeed = 540f;

    private Rigidbody _rb;
    private Vector3 _start;
    private Coroutine _routine;

    void Awake()
    {
        _rb = GetComponent<Rigidbody>();
        _rb.isKinematic = true;
        _rb.interpolation = RigidbodyInterpolation.Interpolate;
    }

    void Start()
    {
        _start = transform.position;
        _routine = StartCoroutine(PatrolRoutine());
    }

    public void StopPatrol()
    {
        if (_routine != null) StopCoroutine(_routine);
        _routine = null;
    }

    private IEnumerator PatrolRoutine()
    {
        WaitForFixedUpdate waitStep = new WaitForFixedUpdate();
        bool toEnd = true;

        while (true)
        {
            Vector3 target = toEnd ? _start + patrolOffset : _start;

            while ((_rb.position - target).sqrMagnitude > 0.0004f)
            {
                Vector3 direction = target - _rb.position;
                direction.y = 0f;
                if (direction.sqrMagnitude > 0.0001f)
                {
                    Quaternion look = Quaternion.LookRotation(direction);
                    _rb.MoveRotation(Quaternion.RotateTowards(_rb.rotation, look, turnSpeed * Time.fixedDeltaTime));
                }

                _rb.MovePosition(Vector3.MoveTowards(_rb.position, target, speed * Time.fixedDeltaTime));
                yield return waitStep;
            }

            yield return new WaitForSeconds(waitTime);
            toEnd = !toEnd;
        }
    }

    void OnDrawGizmosSelected()
    {
        Vector3 start = Application.isPlaying ? _start : transform.position;
        Gizmos.color = Color.red;
        Gizmos.DrawLine(start, start + patrolOffset);
        Gizmos.DrawWireSphere(start + patrolOffset, 0.3f);
    }
}
