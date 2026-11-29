using UnityEngine;
using UnityEngine.InputSystem;

// Going Nuts: base climbing ability. The squirrel can always run up steep surfaces (the Great Tree
// trunk) while holding forward into them; A/D move around the trunk. Climbing costs stamina:
// 5 s by default, then she is out of strength and falls off. Stamina refills when she stands on
// the ground again. Eating an energy bar adds bonus seconds on top (up to 10 s in total).
// Added to the player automatically at scene load, so no manual setup is needed.
[DefaultExecutionOrder(900)]   // after PlayerController, so the climb has the last word on velocity
public class TreeClimb : MonoBehaviour
{
    public float climbSpeed = 3f;
    public float sideSpeed = 2.5f;
    public float reach = 0.8f;
    [Tooltip("Seconds of climbing the squirrel always has.")]
    public float baseStamina = 5f;
    [Tooltip("Maximum seconds with energy-bar bonus.")]
    public float maxBonusStamina = 10f;

    public float Stamina { get; private set; }
    public bool HasBonus => Stamina > baseStamina + 0.01f;
    // Kept for older callers: "power-up active" now means a bonus is on top of the base stamina.
    public bool Active => HasBonus;
    public float Remaining => Stamina;

    // Hook for animation: true while the squirrel is actually running up a wall.
    // Any Animator on the player that has a bool parameter "Climbing" gets it set automatically.
    public bool Climbing
    {
        get => _climbing;
        private set
        {
            if (_climbing == value) return;
            _climbing = value;
            SetAnimatorBool(value);
            ClimbingChanged?.Invoke(value);
        }
    }
    public event System.Action<bool> ClimbingChanged;
    public const string AnimatorParam = "Climbing";
    static readonly int AnimatorParamHash = Animator.StringToHash(AnimatorParam);
    bool _climbing;

    PlayerController _controller;
    Rigidbody _rb;
    CapsuleCollider _capsule;
    bool _exhausted;   // fell off from exhaustion: no climbing until grounded again
    Light _glow;
    GUIStyle _style;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AttachToPlayer()
    {
        GameObject player = null;
        try { player = GameObject.FindWithTag("Player"); } catch (UnityException) { }
        if (player == null)
        {
            PlayerController pc = Object.FindFirstObjectByType<PlayerController>();
            if (pc != null) player = pc.gameObject;
        }
        if (player != null && player.GetComponent<TreeClimb>() == null) player.AddComponent<TreeClimb>();
    }

    void Awake()
    {
        _controller = GetComponent<PlayerController>();
        _rb = GetComponent<Rigidbody>();
        _capsule = GetComponent<CapsuleCollider>();
        Stamina = baseStamina;
    }

    // Energy bar: adds bonus climbing seconds on top of the current stamina.
    public void Activate(float bonusSeconds)
    {
        Stamina = Mathf.Min(Stamina + Mathf.Max(0f, bonusSeconds), maxBonusStamina);
        _exhausted = false;
        if (_glow == null)
        {
            _glow = new GameObject("SugarRushGlow").AddComponent<Light>();
            _glow.transform.SetParent(transform, false);
            _glow.transform.localPosition = Vector3.up * 0.8f;
            _glow.type = LightType.Point;
            _glow.color = new Color(1f, 0.7f, 0.25f);
            _glow.range = 4f;
            _glow.shadows = LightShadows.None;
        }
        GameHUD.Message("Сила батончика! Лазание: " + Stamina.ToString("0") + " с", 2.5f);
    }

    void Update()
    {
        if (_glow != null)
        {
            _glow.enabled = HasBonus;
            _glow.intensity = 2f + Mathf.Sin(Time.time * 12f) * 0.6f;
        }
    }

    void FixedUpdate()
    {
        if (_rb == null) return;

        bool grounded = _controller != null && _controller.IsGrounded;
        if (grounded && !Climbing)
        {
            if (Stamina < baseStamina) Stamina = baseStamina;   // bonus above base is kept
            _exhausted = false;
        }

        Vector2 input = ReadMove();
        Vector3 fwd = transform.forward;
        Vector3 centre = transform.TransformPoint(_capsule != null ? _capsule.center : Vector3.up);
        float radius = _capsule != null ? _capsule.radius * 0.8f : 0.25f;
        LayerMask mask = _controller != null && _controller.groundLayer.value != 0 ? _controller.groundLayer : (LayerMask)Physics.DefaultRaycastLayers;

        bool wall = Physics.SphereCast(centre, radius, fwd, out RaycastHit hit, (_capsule != null ? _capsule.radius : 0.3f) + reach, mask, QueryTriggerInteraction.Ignore)
                    && hit.normal.y < 0.6f && hit.normal.y > -0.4f;

        if (wall && input.y > 0.3f && !_exhausted && Stamina > 0f)
        {
            Climbing = true;
            _rb.useGravity = false;
            Vector3 n = new Vector3(hit.normal.x, 0f, hit.normal.z).normalized;
            Vector3 right = -Vector3.Cross(Vector3.up, n);
            _rb.linearVelocity = Vector3.up * (climbSpeed * input.y) + right * (sideSpeed * input.x) - n * 1.5f;

            Stamina = Mathf.Max(0f, Stamina - Time.fixedDeltaTime);
            if (Stamina <= 0f)
            {
                _exhausted = true;
                StopClimb(false);
                _rb.linearVelocity = n * 2f + Vector3.down * 1f;   // peel off the trunk
                GameHUD.Message("Белка устала и сорвалась!", 2f);
            }
        }
        else if (Climbing)
        {
            // ran over the top edge: a little hop forward onto it
            StopClimb(!wall && input.y > 0.3f);
        }
    }

    void StopClimb(bool mantle)
    {
        Climbing = false;
        if (_rb == null) return;
        _rb.useGravity = true;
        if (mantle) _rb.linearVelocity = Vector3.up * 4f + transform.forward * 3f;
    }

    void OnDisable()
    {
        if (Climbing) StopClimb(false);
    }

    void SetAnimatorBool(bool value)
    {
        foreach (Animator a in GetComponentsInChildren<Animator>())
        {
            if (a == null || a.runtimeAnimatorController == null) continue;
            foreach (AnimatorControllerParameter p in a.parameters)
                if (p.nameHash == AnimatorParamHash && p.type == AnimatorControllerParameterType.Bool) { a.SetBool(AnimatorParamHash, value); break; }
        }
    }

    Vector2 ReadMove()
    {
        Vector2 v = Vector2.zero;
        Keyboard kb = Keyboard.current;
        if (kb != null)
        {
            if (kb.wKey.isPressed || kb.upArrowKey.isPressed) v.y += 1f;
            if (kb.sKey.isPressed || kb.downArrowKey.isPressed) v.y -= 1f;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) v.x += 1f;
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) v.x -= 1f;
        }
        Gamepad pad = Gamepad.current;
        if (pad != null) v += pad.leftStick.ReadValue();
        return Vector2.ClampMagnitude(v, 1f);
    }

    void OnGUI()
    {
        bool full = Mathf.Abs(Stamina - baseStamina) < 0.01f;
        if (!Climbing && full && !HasBonus) return;
        if (_style == null) _style = new GUIStyle(GUI.skin.box) { fontSize = 16, alignment = TextAnchor.MiddleCenter };
        float w = 260f, h = 30f;
        Rect r = new Rect(Screen.width * 0.5f - w * 0.5f, Screen.height - 90f, w, h);
        GUI.Box(r, "");
        Color old = GUI.color;
        GUI.color = HasBonus ? new Color(1f, 0.7f, 0.25f, 0.9f)
                  : Stamina < 1.5f ? new Color(0.9f, 0.25f, 0.2f, 0.9f)
                  : new Color(0.4f, 0.85f, 0.35f, 0.9f);
        float inner = w - 4f;
        GUI.Box(new Rect(r.x + 2f, r.y + 2f, inner * Mathf.Clamp01(Stamina / maxBonusStamina), h - 4f), "");
        GUI.color = new Color(1f, 1f, 1f, 0.8f);
        GUI.Box(new Rect(r.x + 2f + inner * (baseStamina / maxBonusStamina) - 1f, r.y, 2f, h), "");   // 5 s mark
        GUI.color = old;
        GUI.Label(r, "Лазание: " + Stamina.ToString("0.0") + " с", _style);
    }
}
