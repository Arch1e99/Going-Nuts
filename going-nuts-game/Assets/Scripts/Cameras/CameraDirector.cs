using System.Collections;
using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEngine;

public class CameraDirector : MonoBehaviour
{
    public CinemachineCamera playerCamera;
    public CinemachineCamera deathCamera;
    public PlayerHealth playerHealth;
    public int playerPriority = 10;
    public int activePriority = 20;
    public int deathPriority = 30;
    public int inactivePriority = 0;

    private static CameraDirector _instance;
    private readonly Dictionary<CinemachineCamera, Coroutine> _timed = new Dictionary<CinemachineCamera, Coroutine>();

    void Awake()
    {
        _instance = this;
        if (playerCamera != null) playerCamera.Priority = playerPriority;
        if (deathCamera != null) deathCamera.Priority = inactivePriority;
    }

    void OnEnable()
    {
        if (playerHealth == null) return;
        playerHealth.Died += OnPlayerDied;
        playerHealth.Respawned += OnPlayerRespawned;
    }

    void OnDisable()
    {
        if (playerHealth == null) return;
        playerHealth.Died -= OnPlayerDied;
        playerHealth.Respawned -= OnPlayerRespawned;
    }

    void OnDestroy()
    {
        if (_instance == this) _instance = null;
    }

    public static void Activate(CinemachineCamera camera)
    {
        if (camera == null) return;
        camera.Priority = _instance != null ? _instance.activePriority : 20;
    }

    public static void Deactivate(CinemachineCamera camera)
    {
        if (camera == null) return;
        camera.Priority = _instance != null ? _instance.inactivePriority : 0;
    }

    public static void Focus(CinemachineCamera camera, float duration)
    {
        if (camera == null) return;
        if (_instance == null)
        {
            Activate(camera);
            return;
        }
        _instance.FocusFor(camera, duration);
    }

    private void FocusFor(CinemachineCamera camera, float duration)
    {
        if (_timed.TryGetValue(camera, out Coroutine running) && running != null) StopCoroutine(running);
        _timed[camera] = StartCoroutine(FocusRoutine(camera, duration));
    }

    private IEnumerator FocusRoutine(CinemachineCamera camera, float duration)
    {
        Activate(camera);
        yield return new WaitForSeconds(duration);
        Deactivate(camera);
        _timed.Remove(camera);
    }

    private void OnPlayerDied()
    {
        if (deathCamera != null) deathCamera.Priority = deathPriority;
    }

    private void OnPlayerRespawned()
    {
        if (deathCamera != null) deathCamera.Priority = inactivePriority;
    }
}
