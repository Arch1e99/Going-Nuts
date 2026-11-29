using Unity.Cinemachine;
using UnityEngine;

[RequireComponent(typeof(Collider))]
public class CameraZone : MonoBehaviour
{
    public CinemachineCamera zoneCamera;

    void Start()
    {
        GetComponent<Collider>().isTrigger = true;
        if (zoneCamera != null) zoneCamera.Priority = 0;
    }

    void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player")) CameraDirector.Activate(zoneCamera);
    }

    void OnTriggerExit(Collider other)
    {
        if (other.CompareTag("Player")) CameraDirector.Deactivate(zoneCamera);
    }
}
