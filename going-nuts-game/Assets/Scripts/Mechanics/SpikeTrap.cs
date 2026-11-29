using System.Collections;
using UnityEngine;

public class SpikeTrap : MonoBehaviour
{
    public Transform spikes;
    public Collider damageCollider;
    public float hiddenTime = 2.0f;
    public float warningTime = 0.6f;
    public float extendedTime = 1.5f;
    public float moveTime = 0.12f;
    public float retractDepth = 0.45f;
    public float startDelay = 0f;

    private Vector3 _extendedPosition;
    private Vector3 _hiddenPosition;

    void Start()
    {
        _extendedPosition = spikes.localPosition;
        _hiddenPosition = _extendedPosition + Vector3.down * retractDepth;
        StartCoroutine(CycleRoutine());
    }

    private IEnumerator CycleRoutine()
    {
        damageCollider.enabled = false;
        spikes.localPosition = _hiddenPosition;
        if (startDelay > 0f) yield return new WaitForSeconds(startDelay);

        while (true)
        {
            yield return new WaitForSeconds(hiddenTime);

            float t = 0f;
            while (t < warningTime)
            {
                t += Time.deltaTime;
                spikes.localPosition = _hiddenPosition + Vector3.up * (0.1f * Mathf.PingPong(t * 12f, 1f));
                yield return null;
            }

            yield return StartCoroutine(MoveSpikes(_hiddenPosition, _extendedPosition));
            damageCollider.enabled = true;

            yield return new WaitForSeconds(extendedTime);

            damageCollider.enabled = false;
            yield return StartCoroutine(MoveSpikes(_extendedPosition, _hiddenPosition));
        }
    }

    private IEnumerator MoveSpikes(Vector3 from, Vector3 to)
    {
        float t = 0f;
        while (t < moveTime)
        {
            t += Time.deltaTime;
            spikes.localPosition = Vector3.Lerp(from, to, t / moveTime);
            yield return null;
        }
        spikes.localPosition = to;
    }
}
