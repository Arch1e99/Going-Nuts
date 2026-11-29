using System.Collections;
using Unity.Cinemachine;
using UnityEngine;

[RequireComponent(typeof(Collider))]
public class Lever : MonoBehaviour, IInteractable
{
    public Switchable[] targets;
    public Animator animator;
    public CinemachineCamera leverCamera;
    public bool isOn = false;
    public float handleAnimTime = 0.3f;
    public float activationDelay = 1.0f;
    public float cameraHoldTime = 3.0f;

    private static readonly int LeverUpHash = Animator.StringToHash("LeverUp");

    private bool _busy;

    public string Prompt => _busy ? null : (isOn ? "[E] Wylacz dzwignie" : "[E] Pociagnij dzwignie");

    void Start()
    {
        GetComponent<Collider>().isTrigger = true;
        if (leverCamera != null) leverCamera.Priority = 0;
        if (animator != null) animator.SetBool(LeverUpHash, isOn);
    }

    void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player") && other.TryGetComponent(out PlayerInteractor interactor))
        {
            interactor.SetInteractable(this);
        }
    }

    void OnTriggerExit(Collider other)
    {
        if (other.CompareTag("Player") && other.TryGetComponent(out PlayerInteractor interactor))
        {
            interactor.ClearInteractable(this);
        }
    }

    public void Interact(GameObject player)
    {
        if (_busy) return;
        isOn = !isOn;
        StartCoroutine(LeverSwitchEvent());
    }

    private IEnumerator LeverSwitchEvent()
    {
        _busy = true;

        if (animator != null) animator.SetBool(LeverUpHash, isOn);
        yield return new WaitForSeconds(handleAnimTime);

        CameraDirector.Activate(leverCamera);

        yield return new WaitForSeconds(activationDelay);
        foreach (Switchable target in targets)
        {
            if (target != null) target.SetState(isOn);
        }

        yield return new WaitForSeconds(cameraHoldTime);
        CameraDirector.Deactivate(leverCamera);

        _busy = false;
    }
}
