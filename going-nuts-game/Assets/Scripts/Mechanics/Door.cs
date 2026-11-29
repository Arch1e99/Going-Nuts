using Unity.Cinemachine;
using UnityEngine;

public class Door : Switchable
{
    public Animator animator;
    public CinemachineCamera doorCamera;
    public float cameraTime = 2.5f;
    public bool showCameraOnlyOnce = true;

    private static readonly int OpenHash = Animator.StringToHash("Open");

    private bool _open;
    private bool _cameraShown;

    public override bool IsOn => _open;

    void Start()
    {
        if (doorCamera != null) doorCamera.Priority = 0;
        if (animator != null) animator.SetBool(OpenHash, _open);
    }

    public void Open() => SetState(true);

    public void Close() => SetState(false);

    public override void SetState(bool on)
    {
        if (on == _open) return;
        _open = on;

        if (animator != null) animator.SetBool(OpenHash, on);
        GameHUD.Message(on ? "Drzwi sie otwieraja" : "Drzwi sie zamykaja", 1.5f);

        if (on && doorCamera != null && (!showCameraOnlyOnce || !_cameraShown))
        {
            _cameraShown = true;
            CameraDirector.Focus(doorCamera, cameraTime);
        }
    }
}
