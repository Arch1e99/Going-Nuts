using UnityEngine;

// Going Nuts: slowly turns an object around its own vertical axis (used for drifting clouds).
public class CloudDrift : MonoBehaviour
{
    public float degreesPerSecond = 0.4f;
    public float bobHeight = 0f;
    public float bobSpeed = 0.1f;

    private Vector3 _startPos;

    void Start() { _startPos = transform.position; }

    void Update()
    {
        transform.Rotate(0f, degreesPerSecond * Time.deltaTime, 0f, Space.World);
        if (bobHeight > 0f)
            transform.position = _startPos + Vector3.up * Mathf.Sin(Time.time * bobSpeed) * bobHeight;
    }
}
