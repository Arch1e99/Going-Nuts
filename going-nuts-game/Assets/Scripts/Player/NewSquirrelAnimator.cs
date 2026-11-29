using UnityEngine;

// Drives the new skinned flying-squirrel model (Assets/Models/NewSquirrel).
// Lives on the "NewSquirrel" pivot under Player/Body and works independently of
// PlayerAnimator (which keeps driving the old model), so both setups can coexist.
public class NewSquirrelAnimator : MonoBehaviour
{
    public Animator animator;
    [Tooltip("Turn the model towards the movement direction (the player itself always faces the camera).")]
    public bool faceMoveDirection = true;
    public float turnSpeed = 720f;
    public float runThreshold = 0.2f;
    public float crossFade = 0.12f;

    const string Idle = "Idle", Run = "Run", Jump = "Jump", Glide = "Glide", Fall = "Fall", Perch = "Perch", Climb = "Climb";
    static readonly int RunSpeedHash = Animator.StringToHash("RunSpeed");
    static readonly int ClimbingHash = Animator.StringToHash("Climbing");
    static readonly int ClimbStateHash = Animator.StringToHash("Base Layer.Climb");

    PlayerController _controller;
    string _state;
    float _airTime;
    float _jumpTimer;
    float _yaw;
    TreeClimb _climb;
    float _nextClimbLookup;

    void Awake()
    {
        _controller = GetComponentInParent<PlayerController>();
        if (animator == null) animator = GetComponentInChildren<Animator>();
    }

    void OnEnable()
    {
        if (_controller != null) _controller.Jumped += OnJumped;
        _state = null;
    }

    void OnDisable()
    {
        if (_controller != null) _controller.Jumped -= OnJumped;
    }

    void OnJumped()
    {
        _jumpTimer = 0.3f;
        Play(Jump, 0.05f, true);
    }

    void Update()
    {
        if (_controller == null || animator == null) return;
        float dt = Time.deltaTime;
        bool grounded = _controller.IsGrounded;
        _airTime = grounded ? 0f : _airTime + dt;
        _jumpTimer -= dt;
        float speed = _controller.HorizontalSpeed;

        // TreeClimb (energy bar power-up) is added to the player at runtime.
        if (_climb == null && Time.time >= _nextClimbLookup)
        {
            _climb = _controller.GetComponent<TreeClimb>();
            _nextClimbLookup = Time.time + 0.5f;
        }
        bool climbing = _climb != null && _climb.Climbing && animator.HasState(0, ClimbStateHash);
        animator.SetBool(ClimbingHash, climbing);

        string next;
        if (climbing)
        {
            next = Climb;
            _jumpTimer = 0f;
        }
        else if (grounded && _jumpTimer < 0.2f)
        {
            if (_controller.IsCrouching) next = Perch;
            else if (speed > runThreshold) next = Run;
            else next = Idle;
        }
        else if (_jumpTimer > 0f) next = Jump;
        else if (_controller.IsGliding) next = Glide;
        else if (_airTime > 0.15f) next = Fall;
        else next = _state ?? Idle;

        Play(next, crossFade, false);
        animator.SetFloat(RunSpeedHash, Mathf.Clamp(speed / Mathf.Max(0.1f, _controller.walkSpeed * 1.3f), 0.6f, 2.2f));

        if (climbing)
        {
            _yaw = Mathf.MoveTowardsAngle(_yaw, 0f, turnSpeed * dt);   // face the trunk
            transform.localRotation = Quaternion.Euler(0f, _yaw, 0f);
        }
        else if (faceMoveDirection)
        {
            Vector3 move = _controller.MoveDirection;
            move.y = 0f;
            if (move.sqrMagnitude > 0.01f && (speed > runThreshold || !grounded))
            {
                Vector3 local = _controller.transform.InverseTransformDirection(move);
                float target = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
                _yaw = Mathf.MoveTowardsAngle(_yaw, target, turnSpeed * dt);
            }
            else if (grounded)
            {
                _yaw = Mathf.MoveTowardsAngle(_yaw, 0f, turnSpeed * 0.25f * dt);
            }
            transform.localRotation = Quaternion.Euler(0f, _yaw, 0f);
        }
    }

    void Play(string state, float fade, bool restart)
    {
        if (!restart && state == _state) return;
        _state = state;
        animator.CrossFadeInFixedTime(state, fade, 0, 0f);
    }
}
