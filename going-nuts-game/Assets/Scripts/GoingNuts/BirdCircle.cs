using UnityEngine;

// Going Nuts: a simple bird that circles around a point and flaps its wings.
public class BirdCircle : MonoBehaviour
{
    public Vector3 center;
    public float radius = 30f;
    public float speed = 8f;
    public float bobHeight = 2f;
    public float phase;
    public bool clockwise;
    public Transform leftWing;
    public Transform rightWing;
    public float flapSpeed = 9f;
    public float flapAngle = 40f;

    private float _angle;

    void Start() { _angle = phase; }

    void Update()
    {
        float dir = clockwise ? -1f : 1f;
        _angle += dir * speed / Mathf.Max(radius, 0.1f) * Time.deltaTime;
        Vector3 offset = new Vector3(Mathf.Cos(_angle), 0f, Mathf.Sin(_angle)) * radius;
        Vector3 pos = center + offset + Vector3.up * Mathf.Sin(Time.time * 0.6f + phase) * bobHeight;
        Vector3 tangent = new Vector3(-Mathf.Sin(_angle), 0f, Mathf.Cos(_angle)) * dir;
        transform.position = pos;
        transform.rotation = Quaternion.LookRotation(tangent) * Quaternion.Euler(0f, 0f, 12f * -dir);

        // flap, with short glides in between
        float glide = Mathf.Sin(Time.time * 0.7f + phase * 3f) > 0.6f ? 0.15f : 1f;
        float flap = Mathf.Sin(Time.time * flapSpeed + phase * 5f) * flapAngle * glide;
        if (leftWing != null) leftWing.localRotation = Quaternion.Euler(0f, 0f, flap);
        if (rightWing != null) rightWing.localRotation = Quaternion.Euler(0f, 0f, -flap);
    }
}
