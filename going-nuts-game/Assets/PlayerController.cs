using System;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Rigidbody))]
[RequireComponent(typeof(CapsuleCollider))]
public class PlayerController : MonoBehaviour
{
    [Header("Ustawienia Podstawowe")]
    public float walkSpeed = 5.0f;
    public float acceleration = 60.0f;
    [Range(0f, 1f)] public float airControl = 0.4f;
    public Transform body;

    [Header("Kamera Trzecioosobowa")]
    public Transform cameraPivot;
    public Transform cameraTransform;
    public float cameraDistance = 4.0f;
    public float cameraCollisionRadius = 0.25f;
    public LayerMask cameraCollisionMask;
    public CinemachineCamera followCamera;

    [Header("Obrot")]
    public float lookSensitivity = 0.1f;
    public float gamepadLookSpeed = 180.0f;
    public float minPitch = -40.0f;
    public float maxPitch = 70.0f;

    [Header("Proste Mechaniki")]
    public float sprintMultiplier = 1.8f;
    public float sneakMultiplier = 0.4f;
    public float crouchMultiplier = 0.5f;
    public float crouchHeight = 1.0f;
    public float crouchTransitionSpeed = 10.0f;

    [Header("Wytrzymalosc")]
    public float maxStamina = 3.0f;
    public float staminaRegenRate = 1.0f;
    public float staminaRegenDelay = 1.0f;
    public float minStaminaToSprint = 1.0f;

    [Header("Zaawansowane Mechaniki")]
    public float jumpForce = 6.0f;
    public int maxAirJumps = 1;
    [Range(0f, 1f)] public float jumpCutMultiplier = 0.5f;
    public float fallGravityMultiplier = 2.0f;
    public float coyoteTime = 0.15f;
    public float jumpBufferTime = 0.15f;
    public float groundCheckDistance = 0.1f;
    [Range(0f, 90f)] public float maxGroundAngle = 50.0f;
    public LayerMask groundLayer;

    [Header("Szybowanie")]
    public bool enableGlide = true;
    public float glideFallSpeed = 3.0f;

    [Header("Dash")]
    public float dashSpeed = 18.0f;
    public float dashDuration = 0.2f;
    public float dashCooldown = 1.0f;

    [Header("Kamera")]
    public float sprintFovBonus = 10.0f;
    public float dashFovBonus = 20.0f;
    public float fovLerpSpeed = 8.0f;

    [Header("HUD")]
    public bool showHud = true;

    [System.NonSerialized] public float bonusSpeed;
    [System.NonSerialized] public float bonusJumpForce;
    [System.NonSerialized] public float speedMultiplier = 1f;

    public Vector3 MoveDirection => GetMoveDirection();
    public bool IsGrounded => _isGrounded;
    public float CurrentWalkSpeed => (walkSpeed + bonusSpeed) * speedMultiplier;
    public float CurrentJumpForce => jumpForce + bonusJumpForce;
    public bool IsSprinting => _isSprinting;
    public bool IsCrouching => _isCrouching;
    public bool IsSneaking => _sneakHeld && !_isCrouching;
    public bool IsDashing => _isDashing;
    public bool IsGliding => _isGliding;
    public float HorizontalSpeed
    {
        get
        {
            if (_rb == null) return 0f;
            Vector3 v = _rb.linearVelocity - _lastPlatformVelocity;
            return new Vector3(v.x, 0f, v.z).magnitude;
        }
    }

    public event Action Jumped;
    public event Action Dashed;

    private Vector3 _platformVelocity;
    private Vector3 _lastPlatformVelocity;
    private float _controlLockedUntil = float.NegativeInfinity;

    private Rigidbody _rb;
    private CapsuleCollider _capsule;
    private Camera _camera;

    private Vector2 _moveInput;
    private Vector2 _lookInput;
    private bool _lookFromStick;
    private float _yaw;
    private float _pitch;

    private bool _sprintHeld;
    private bool _sneakHeld;
    private bool _crouchHeld;
    private bool _isSprinting;
    private bool _isCrouching;

    private float _stamina;
    private float _lastStaminaUseTime;
    private bool _exhausted;

    private bool _isGrounded;
    private float _lastGroundedTime = float.NegativeInfinity;
    private float _jumpBufferedUntil = float.NegativeInfinity;
    private int _airJumpsLeft;
    private bool _jumpCutRequested;
    private bool _jumpHeld;
    private bool _isGliding;
    private bool _canCutJump;

    private bool _dashRequested;
    private bool _isDashing;
    private bool _canAirDash;
    private float _dashEndTime;
    private float _nextDashTime;
    private Vector3 _dashDirection;

    private float _standHeight;
    private Vector3 _standCenter;
    private Vector3 _pivotStandPos;
    private float _currentCameraDistance;
    private Vector3 _bodyStandPos;
    private Vector3 _bodyStandScale;
    private float _baseFov;

    void Reset()
    {
        groundLayer = LayerMask.GetMask("Ground");
        cameraCollisionMask = LayerMask.GetMask("Ground");
        Camera cam = GetComponentInChildren<Camera>();
        if (cam != null)
        {
            cameraTransform = cam.transform;
            if (cam.transform.parent != transform) cameraPivot = cam.transform.parent;
        }
        MeshRenderer mesh = GetComponentInChildren<MeshRenderer>();
        if (mesh != null && mesh.transform != transform) body = mesh.transform;
    }

    void Start()
    {
        _rb = GetComponent<Rigidbody>();
        _capsule = GetComponent<CapsuleCollider>();
        _rb.freezeRotation = true;
        _rb.interpolation = RigidbodyInterpolation.Interpolate;
        _rb.sleepThreshold = 0f;

        _standHeight = _capsule.height;
        _standCenter = _capsule.center;
        _stamina = maxStamina;
        _airJumpsLeft = maxAirJumps;
        _yaw = transform.eulerAngles.y;

        if (cameraTransform == null)
        {
            Camera cam = GetComponentInChildren<Camera>();
            if (cam != null) cameraTransform = cam.transform;
        }

        if (cameraPivot == null && cameraTransform != null) cameraPivot = cameraTransform.parent;

        if (cameraTransform != null) _camera = cameraTransform.GetComponent<Camera>();

        if (cameraPivot != null)
        {
            _pivotStandPos = cameraPivot.localPosition;
            _pitch = Mathf.Clamp(NormalizeAngle(cameraPivot.localEulerAngles.x), minPitch, maxPitch);
        }

        _currentCameraDistance = cameraDistance;

        if (_camera != null) _baseFov = _camera.fieldOfView;
        if (followCamera != null) _baseFov = followCamera.Lens.FieldOfView;

        if (body != null)
        {
            _bodyStandPos = body.localPosition;
            _bodyStandScale = body.localScale;
        }

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    public void OnMove(InputAction.CallbackContext context)
    {
        _moveInput = Vector2.ClampMagnitude(context.ReadValue<Vector2>(), 1f);
    }

    public void OnLook(InputAction.CallbackContext context)
    {
        _lookInput = context.ReadValue<Vector2>();
        _lookFromStick = context.control != null && !(context.control.device is Pointer);
    }

    public void OnSprint(InputAction.CallbackContext context)
    {
        if (context.performed) _sprintHeld = true;
        else if (context.canceled) _sprintHeld = false;
    }

    public void OnWalk(InputAction.CallbackContext context)
    {
        if (context.performed) _sneakHeld = true;
        else if (context.canceled) _sneakHeld = false;
    }

    public void OnCrouch(InputAction.CallbackContext context)
    {
        if (context.performed) _crouchHeld = true;
        else if (context.canceled) _crouchHeld = false;
    }

    public void OnJump(InputAction.CallbackContext context)
    {
        if (context.performed)
        {
            _jumpBufferedUntil = Time.time + jumpBufferTime;
            _jumpHeld = true;
        }
        else if (context.canceled)
        {
            _jumpCutRequested = true;
            _jumpHeld = false;
        }
    }

    public void OnDash(InputAction.CallbackContext context)
    {
        if (context.performed) _dashRequested = true;
    }

    void Update()
    {
        RotateView();
        UpdateStamina();
        UpdateCrouchVisuals();
        UpdateFov();
    }

    void LateUpdate()
    {
        UpdateCameraDistance();
    }

    void FixedUpdate()
    {
        _rb.MoveRotation(Quaternion.Euler(0f, _yaw, 0f));

        CheckGround();
        UpdateCrouchState();
        HandleDash();

        if (_isDashing)
        {
            _rb.linearVelocity = _dashDirection * dashSpeed;
            _lastPlatformVelocity = Vector3.zero;
            _platformVelocity = Vector3.zero;
            return;
        }

        HandleJump();
        if (Time.time >= _controlLockedUntil) MovePlayer();
        HandleGlide();
        if (!_isGliding) ApplyExtraGravity();

        _lastPlatformVelocity = _platformVelocity;
        _platformVelocity = Vector3.zero;
    }

    public void AddPlatformVelocity(Vector3 velocity)
    {
        _platformVelocity += velocity;
    }

    public void ApplyKnockback(Vector3 velocity, float lockTime)
    {
        if (_isDashing) return;
        _rb.linearVelocity = velocity;
        _controlLockedUntil = Time.time + lockTime;
        _isGrounded = false;
        _canCutJump = false;
    }

    public void Teleport(Vector3 position)
    {
        _rb.linearVelocity = Vector3.zero;
        _rb.position = position;
        transform.position = position;
        _isDashing = false;
        _rb.useGravity = true;
        _platformVelocity = Vector3.zero;
    }

    private void RotateView()
    {
        Vector2 delta = _lookFromStick
            ? _lookInput * (gamepadLookSpeed * Time.deltaTime)
            : _lookInput * lookSensitivity;

        _yaw += delta.x;
        _pitch = Mathf.Clamp(_pitch - delta.y, minPitch, maxPitch);

        if (cameraPivot != null)
        {
            cameraPivot.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
        }
    }

    private void UpdateCameraDistance()
    {
        if (followCamera != null || cameraPivot == null || cameraTransform == null) return;

        float targetDistance = cameraDistance;
        Vector3 origin = cameraPivot.position;
        Vector3 direction = -cameraPivot.forward;

        if (Physics.SphereCast(origin, cameraCollisionRadius, direction, out RaycastHit hit, cameraDistance, cameraCollisionMask, QueryTriggerInteraction.Ignore))
        {
            targetDistance = Mathf.Max(0.3f, hit.distance);
        }

        _currentCameraDistance = targetDistance < _currentCameraDistance
            ? targetDistance
            : Mathf.Lerp(_currentCameraDistance, targetDistance, 1f - Mathf.Exp(-10f * Time.deltaTime));

        cameraTransform.localPosition = new Vector3(0f, 0f, -_currentCameraDistance);
        cameraTransform.localRotation = Quaternion.identity;
    }

    private void CheckGround()
    {
        float radius = _capsule.radius * 0.95f;
        Vector3 origin = transform.TransformPoint(_capsule.center);
        float distance = _capsule.height * 0.5f - radius + groundCheckDistance;

        bool hit = Physics.SphereCast(origin, radius, Vector3.down, out RaycastHit info, distance, groundLayer, QueryTriggerInteraction.Ignore);
        bool walkable = hit && Vector3.Angle(info.normal, Vector3.up) <= maxGroundAngle;

        _isGrounded = walkable && _rb.linearVelocity.y - _platformVelocity.y <= 0.1f;

        if (_isGrounded)
        {
            _lastGroundedTime = Time.time;
            _airJumpsLeft = maxAirJumps;
            _canAirDash = true;
            _canCutJump = false;
        }
    }

    private void HandleJump()
    {
        if (Time.time <= _jumpBufferedUntil)
        {
            if (Time.time - _lastGroundedTime <= coyoteTime)
            {
                Jump();
                _lastGroundedTime = float.NegativeInfinity;
            }
            else if (_airJumpsLeft > 0)
            {
                Jump();
                _airJumpsLeft--;
            }
        }

        if (_jumpCutRequested)
        {
            Vector3 v = _rb.linearVelocity;
            if (_canCutJump && v.y > 0f)
            {
                _rb.linearVelocity = new Vector3(v.x, v.y * jumpCutMultiplier, v.z);
            }
            _canCutJump = false;
            _jumpCutRequested = false;
        }
    }

    private void Jump()
    {
        Vector3 v = _rb.linearVelocity;
        _rb.linearVelocity = new Vector3(v.x, 0f, v.z);
        _rb.AddForce(Vector3.up * CurrentJumpForce, ForceMode.Impulse);

        _jumpBufferedUntil = float.NegativeInfinity;
        _isGrounded = false;
        _canCutJump = true;
        Jumped?.Invoke();
    }

    private void HandleDash()
    {
        if (_isDashing && Time.time >= _dashEndTime)
        {
            _isDashing = false;
            _rb.useGravity = true;
        }

        if (!_dashRequested) return;
        _dashRequested = false;

        if (_isDashing || Time.time < _nextDashTime) return;
        if (!_isGrounded && !_canAirDash) return;

        Vector3 direction = GetMoveDirection();
        if (direction.sqrMagnitude < 0.01f) direction = transform.forward;

        _dashDirection = direction.normalized;
        _isDashing = true;
        _dashEndTime = Time.time + dashDuration;
        _nextDashTime = Time.time + dashCooldown;
        _rb.useGravity = false;
        _canCutJump = false;

        if (!_isGrounded) _canAirDash = false;
        Dashed?.Invoke();
    }

    private void MovePlayer()
    {
        float speed = CurrentWalkSpeed;
        if (_isCrouching) speed *= crouchMultiplier;
        else if (_sneakHeld) speed *= sneakMultiplier;
        else if (_isSprinting) speed *= sprintMultiplier;

        Vector3 platformHorizontal = new Vector3(_platformVelocity.x, 0f, _platformVelocity.z);
        Vector3 targetVelocity = GetMoveDirection() * speed + platformHorizontal;
        Vector3 velocity = _rb.linearVelocity;
        Vector3 horizontal = new Vector3(velocity.x, 0f, velocity.z);

        float control = _isGrounded ? 1f : airControl;
        Vector3 newHorizontal = Vector3.MoveTowards(horizontal, targetVelocity, acceleration * control * Time.fixedDeltaTime);

        _rb.AddForce(newHorizontal - horizontal, ForceMode.VelocityChange);

        if (_isGrounded && _platformVelocity.y < 0f)
        {
            Vector3 v = _rb.linearVelocity;
            _rb.linearVelocity = new Vector3(v.x, _platformVelocity.y, v.z);
        }
    }

    private void HandleGlide()
    {
        Vector3 v = _rb.linearVelocity;
        _isGliding = enableGlide && _jumpHeld && !_isGrounded && v.y < 0f;
        if (_isGliding && v.y < -glideFallSpeed)
        {
            _rb.linearVelocity = new Vector3(v.x, -glideFallSpeed, v.z);
        }
    }

    private void ApplyExtraGravity()
    {
        if (!_isGrounded && _rb.linearVelocity.y < 0f)
        {
            _rb.AddForce(Physics.gravity * (fallGravityMultiplier - 1f), ForceMode.Acceleration);
        }
    }

    private Vector3 GetMoveDirection()
    {
        Vector3 forward = Quaternion.Euler(0f, _yaw, 0f) * Vector3.forward;
        Vector3 right = Quaternion.Euler(0f, _yaw, 0f) * Vector3.right;
        return forward * _moveInput.y + right * _moveInput.x;
    }

    private void UpdateStamina()
    {
        bool moving = _moveInput.sqrMagnitude > 0.01f;
        bool canSprint = !_exhausted && !_isCrouching && !_sneakHeld && moving;
        _isSprinting = _sprintHeld && canSprint;

        if (_isSprinting && _isGrounded)
        {
            _stamina -= Time.deltaTime;
            _lastStaminaUseTime = Time.time;

            if (_stamina <= 0f)
            {
                _stamina = 0f;
                _exhausted = true;
                _isSprinting = false;
            }
        }
        else if (Time.time - _lastStaminaUseTime >= staminaRegenDelay)
        {
            _stamina = Mathf.Min(maxStamina, _stamina + staminaRegenRate * Time.deltaTime);
        }

        if (_exhausted && _stamina >= minStaminaToSprint)
        {
            _exhausted = false;
        }
    }

    private void UpdateCrouchState()
    {
        bool wantsCrouch = _crouchHeld;

        if (!wantsCrouch && _isCrouching && IsCeilingBlocked())
        {
            wantsCrouch = true;
        }

        if (wantsCrouch == _isCrouching) return;
        _isCrouching = wantsCrouch;

        float height = _isCrouching ? crouchHeight : _standHeight;
        _capsule.height = height;
        _capsule.center = _standCenter + Vector3.down * ((_standHeight - height) * 0.5f);
    }

    private bool IsCeilingBlocked()
    {
        float radius = _capsule.radius * 0.95f;
        float bottom = _standCenter.y - _standHeight * 0.5f;
        Vector3 crouchTop = transform.TransformPoint(new Vector3(_standCenter.x, bottom + crouchHeight - _capsule.radius, _standCenter.z));
        Vector3 standTop = transform.TransformPoint(new Vector3(_standCenter.x, bottom + _standHeight - _capsule.radius, _standCenter.z));

        return Physics.CheckCapsule(crouchTop, standTop, radius, groundLayer, QueryTriggerInteraction.Ignore);
    }

    private void UpdateCrouchVisuals()
    {
        float heightDelta = _isCrouching ? _standHeight - crouchHeight : 0f;
        float t = 1f - Mathf.Exp(-crouchTransitionSpeed * Time.deltaTime);

        if (cameraPivot != null)
        {
            Vector3 target = _pivotStandPos + Vector3.down * heightDelta;
            cameraPivot.localPosition = Vector3.Lerp(cameraPivot.localPosition, target, t);
        }

        if (body != null)
        {
            float ratio = (_standHeight - heightDelta) / _standHeight;
            Vector3 targetScale = new Vector3(_bodyStandScale.x, _bodyStandScale.y * ratio, _bodyStandScale.z);
            Vector3 targetPos = _bodyStandPos + Vector3.down * (heightDelta * 0.5f);
            body.localScale = Vector3.Lerp(body.localScale, targetScale, t);
            body.localPosition = Vector3.Lerp(body.localPosition, targetPos, t);
        }
    }

    private void UpdateFov()
    {
        if (_camera == null && followCamera == null) return;

        float target = _baseFov;
        if (_isDashing) target += dashFovBonus;
        else if (_isSprinting) target += sprintFovBonus;

        float t = 1f - Mathf.Exp(-fovLerpSpeed * Time.deltaTime);
        if (followCamera != null)
        {
            followCamera.Lens.FieldOfView = Mathf.Lerp(followCamera.Lens.FieldOfView, target, t);
            return;
        }

        _camera.fieldOfView = Mathf.Lerp(_camera.fieldOfView, target, t);
    }

    private static float NormalizeAngle(float angle)
    {
        angle %= 360f;
        return angle > 180f ? angle - 360f : angle;
    }

    private string GetStateName()
    {
        if (_isDashing) return "Dash";
        if (_isGliding) return "Szybowanie";
        if (!_isGrounded) return "W powietrzu";
        if (_isCrouching) return "Kucanie";
        if (_sneakHeld) return "Skradanie";
        if (_isSprinting) return "Sprint";
        return _moveInput.sqrMagnitude > 0.01f ? "Chod" : "Stoi";
    }

    void OnGUI()
    {
        if (!showHud || _rb == null) return;

        GUILayout.BeginArea(new Rect(10, 10, 260, 140), GUI.skin.box);
        GUILayout.Label("Stan: " + GetStateName());
        GUILayout.Label("Wytrzymalosc: " + _stamina.ToString("0.0") + " / " + maxStamina.ToString("0.0") + (_exhausted ? " (zmeczenie)" : ""));
        GUILayout.Label("Skoki w powietrzu: " + _airJumpsLeft + " / " + maxAirJumps);
        float dashLeft = Mathf.Max(0f, _nextDashTime - Time.time);
        GUILayout.Label(dashLeft > 0f ? "Dash: " + dashLeft.ToString("0.0") + " s" : "Dash: gotowy");
        GUILayout.Label("Predkosc: " + new Vector3(_rb.linearVelocity.x, 0f, _rb.linearVelocity.z).magnitude.ToString("0.0") + " m/s");
        GUILayout.EndArea();
    }

    void OnDrawGizmosSelected()
    {
        CapsuleCollider capsule = GetComponent<CapsuleCollider>();
        if (capsule == null) return;

        float radius = capsule.radius * 0.95f;
        Vector3 origin = transform.TransformPoint(capsule.center);
        float distance = capsule.height * 0.5f - radius + groundCheckDistance;

        Gizmos.color = _isGrounded ? Color.green : Color.red;
        Gizmos.DrawWireSphere(origin + Vector3.down * distance, radius);
    }
}
