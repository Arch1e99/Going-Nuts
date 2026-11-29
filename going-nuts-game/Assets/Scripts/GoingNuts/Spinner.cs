using UnityEngine;

// Going Nuts: spins an object around its local axis (fan blades, whirlwind).
public class Spinner : MonoBehaviour
{
    public Vector3 axis = Vector3.up;
    public float degreesPerSecond = 180f;

    void Update()
    {
        transform.Rotate(axis, degreesPerSecond * Time.deltaTime, Space.Self);
    }
}
