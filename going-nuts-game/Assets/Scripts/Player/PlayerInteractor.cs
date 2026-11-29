using System;
using UnityEngine;
using UnityEngine.InputSystem;

public interface IInteractable
{
    string Prompt { get; }
    void Interact(GameObject player);
}

public class PlayerInteractor : MonoBehaviour
{
    private IInteractable _current;

    public event Action Interacted;

    public string CurrentPrompt => HasInteractable ? _current.Prompt : null;

    private bool HasInteractable => _current is UnityEngine.Object obj && obj != null;

    public void SetInteractable(IInteractable interactable)
    {
        _current = interactable;
    }

    public void ClearInteractable(IInteractable interactable)
    {
        if (_current == interactable) _current = null;
    }

    public void OnInteract(InputAction.CallbackContext context)
    {
        if (context.performed) TryInteract();
    }

    public void TryInteract()
    {
        if (!HasInteractable) return;
        _current.Interact(gameObject);
        Interacted?.Invoke();
    }
}
