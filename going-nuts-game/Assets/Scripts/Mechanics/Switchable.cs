using UnityEngine;

public abstract class Switchable : MonoBehaviour
{
    public abstract bool IsOn { get; }

    public abstract void SetState(bool on);

    public void Toggle()
    {
        SetState(!IsOn);
    }
}
