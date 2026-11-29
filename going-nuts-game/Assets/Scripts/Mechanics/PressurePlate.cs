using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Collider))]
public class PressurePlate : MonoBehaviour
{
    public Switchable[] targets;
    public Transform plateVisual;
    public float pressDepth = 0.06f;
    public Color pressedColor = new Color(0.3f, 0.9f, 0.3f);

    private readonly HashSet<Collider> _occupants = new HashSet<Collider>();
    private Vector3 _plateUpPosition;
    private Renderer _plateRenderer;
    private Color _baseColor;

    public bool IsPressed => _occupants.Count > 0;

    void Start()
    {
        GetComponent<Collider>().isTrigger = true;
        if (plateVisual != null)
        {
            _plateUpPosition = plateVisual.localPosition;
            _plateRenderer = plateVisual.GetComponent<Renderer>();
            if (_plateRenderer != null) _baseColor = _plateRenderer.material.color;
        }
    }

    void FixedUpdate()
    {
        if (_occupants.RemoveWhere(c => c == null || !c.enabled || !c.gameObject.activeInHierarchy) > 0 && !IsPressed)
        {
            ApplyState(false);
        }
    }

    void OnTriggerEnter(Collider other)
    {
        if (!IsActivator(other)) return;
        bool wasPressed = IsPressed;
        _occupants.Add(other);
        if (!wasPressed) ApplyState(true);
    }

    void OnTriggerExit(Collider other)
    {
        if (!_occupants.Remove(other)) return;
        if (!IsPressed) ApplyState(false);
    }

    private static bool IsActivator(Collider other)
    {
        return other.CompareTag("Player") || other.CompareTag("Pushable");
    }

    private void ApplyState(bool pressed)
    {
        foreach (Switchable target in targets)
        {
            if (target != null) target.SetState(pressed);
        }

        if (plateVisual != null)
        {
            plateVisual.localPosition = _plateUpPosition + (pressed ? Vector3.down * pressDepth : Vector3.zero);
            if (_plateRenderer != null) _plateRenderer.material.color = pressed ? pressedColor : _baseColor;
        }
    }
}
