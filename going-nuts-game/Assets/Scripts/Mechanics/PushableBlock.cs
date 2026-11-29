using System.Collections;
using UnityEngine;

[RequireComponent(typeof(Rigidbody), typeof(BoxCollider))]
public class PushableBlock : MonoBehaviour
{
    public float gridSize = 1f;
    public float pushDelay = 0.25f;
    public float moveDuration = 0.25f;
    public LayerMask blockingMask = ~0;

    public bool IsMoving { get; private set; }

    private Rigidbody _rb;
    private BoxCollider _box;
    private float _pushTimer;
    private bool _pushedThisStep;
    private Vector3 _pushDirection;

    void Awake()
    {
        _rb = GetComponent<Rigidbody>();
        _box = GetComponent<BoxCollider>();
        _rb.isKinematic = true;
        _rb.interpolation = RigidbodyInterpolation.Interpolate;
    }

    void FixedUpdate()
    {
        if (!_pushedThisStep) _pushTimer = 0f;
        _pushedThisStep = false;
    }

    void OnCollisionStay(Collision collision)
    {
        if (IsMoving || !collision.gameObject.CompareTag("Player")) return;
        if (!collision.gameObject.TryGetComponent(out PlayerController player)) return;

        Vector3 input = player.MoveDirection;
        input.y = 0f;
        if (input.sqrMagnitude < 0.25f) return;

        Vector3 direction = SnapToAxis(input);
        Vector3 toBlock = transform.position - collision.transform.position;
        toBlock.y = 0f;
        if (Vector3.Dot(SnapToAxis(toBlock), direction) < 0.9f) return;

        _pushedThisStep = true;
        if (direction != _pushDirection)
        {
            _pushDirection = direction;
            _pushTimer = 0f;
        }

        _pushTimer += Time.fixedDeltaTime;
        if (_pushTimer >= pushDelay)
        {
            _pushTimer = 0f;
            TryPush(direction);
        }
    }

    public bool TryPush(Vector3 direction)
    {
        if (IsMoving) return false;
        Vector3 target = _rb.position + direction * gridSize;
        if (!CanMoveTo(target)) return false;
        StartCoroutine(MoveRoutine(target));
        return true;
    }

    private bool CanMoveTo(Vector3 target)
    {
        Vector3 halfExtents = Vector3.Scale(_box.size, transform.lossyScale) * 0.45f;
        Vector3 center = target + transform.rotation * Vector3.Scale(_box.center, transform.lossyScale);

        foreach (Collider hit in Physics.OverlapBox(center, halfExtents, transform.rotation, blockingMask, QueryTriggerInteraction.Ignore))
        {
            if (hit != _box) return false;
        }

        return Physics.Raycast(center, Vector3.down, halfExtents.y + 0.6f, blockingMask, QueryTriggerInteraction.Ignore);
    }

    private IEnumerator MoveRoutine(Vector3 target)
    {
        IsMoving = true;
        WaitForFixedUpdate waitStep = new WaitForFixedUpdate();
        Vector3 start = _rb.position;
        float t = 0f;

        while (t < moveDuration)
        {
            t += Time.fixedDeltaTime;
            _rb.MovePosition(Vector3.Lerp(start, target, Mathf.SmoothStep(0f, 1f, t / moveDuration)));
            yield return waitStep;
        }

        _rb.MovePosition(target);
        yield return waitStep;
        IsMoving = false;
    }

    private static Vector3 SnapToAxis(Vector3 v)
    {
        return Mathf.Abs(v.x) > Mathf.Abs(v.z)
            ? new Vector3(Mathf.Sign(v.x), 0f, 0f)
            : new Vector3(0f, 0f, Mathf.Sign(v.z));
    }
}
