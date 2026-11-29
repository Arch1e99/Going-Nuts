using UnityEngine;

[RequireComponent(typeof(PlayerController))]
public class PlayerAnimator : MonoBehaviour
{
    public Animator animator;
    public float walkThreshold = 0.2f;

    private static readonly int SpeedHash = Animator.StringToHash("Speed");
    private static readonly int AnimSpeedHash = Animator.StringToHash("AnimSpeed");
    private static readonly int AirTimeHash = Animator.StringToHash("AirTime");
    private static readonly int IsWalkingHash = Animator.StringToHash("isWalking");
    private static readonly int IsRunningHash = Animator.StringToHash("isRunning");
    private static readonly int IsSneakingHash = Animator.StringToHash("isSneaking");
    private static readonly int IsCrouchingHash = Animator.StringToHash("isCrouching");
    private static readonly int IsGroundedHash = Animator.StringToHash("isGrounded");
    private static readonly int IsDeadHash = Animator.StringToHash("isDead");
    private static readonly int JumpedHash = Animator.StringToHash("jumped");
    private static readonly int DashHash = Animator.StringToHash("Dash");
    private static readonly int AttackHash = Animator.StringToHash("Attack");
    private static readonly int HurtHash = Animator.StringToHash("Hurt");
    private static readonly int InteractHash = Animator.StringToHash("Interact");
    private static readonly int CollectHash = Animator.StringToHash("Collect");

    private PlayerController _controller;
    private PlayerHealth _health;
    private PlayerCombat _combat;
    private PlayerInteractor _interactor;
    private PlayerStats _stats;
    private Inventory _inventory;
    private float _airTime;

    void Awake()
    {
        _controller = GetComponent<PlayerController>();
        _health = GetComponent<PlayerHealth>();
        _combat = GetComponent<PlayerCombat>();
        _interactor = GetComponent<PlayerInteractor>();
        _stats = GetComponent<PlayerStats>();
        _inventory = GetComponent<Inventory>();
        if (animator == null && _controller.body != null) animator = _controller.body.GetComponent<Animator>();
    }

    void OnEnable()
    {
        _controller.Jumped += OnJumped;
        _controller.Dashed += OnDashed;
        if (_combat != null) _combat.Attacked += OnAttacked;
        if (_health != null) _health.Damaged += OnDamaged;
        if (_interactor != null) _interactor.Interacted += OnInteracted;
        if (_stats != null) _stats.PowerUpCollected += OnCollected;
        if (_inventory != null) _inventory.ItemAdded += OnCollected;
    }

    void OnDisable()
    {
        _controller.Jumped -= OnJumped;
        _controller.Dashed -= OnDashed;
        if (_combat != null) _combat.Attacked -= OnAttacked;
        if (_health != null) _health.Damaged -= OnDamaged;
        if (_interactor != null) _interactor.Interacted -= OnInteracted;
        if (_stats != null) _stats.PowerUpCollected -= OnCollected;
        if (_inventory != null) _inventory.ItemAdded -= OnCollected;
    }

    void Update()
    {
        if (animator == null) return;

        bool grounded = _controller.IsGrounded;
        _airTime = grounded ? 0f : _airTime + Time.deltaTime;

        float speed = _controller.HorizontalSpeed;
        bool walking = grounded && speed > walkThreshold;

        animator.SetFloat(SpeedHash, speed);
        animator.SetFloat(AnimSpeedHash, Mathf.Clamp(speed / Mathf.Max(0.1f, _controller.walkSpeed), 0.5f, 2.5f));
        animator.SetFloat(AirTimeHash, _airTime);
        animator.SetBool(IsGroundedHash, grounded);
        animator.SetBool(IsWalkingHash, walking);
        animator.SetBool(IsRunningHash, walking && _controller.IsSprinting);
        animator.SetBool(IsSneakingHash, _controller.IsSneaking);
        animator.SetBool(IsCrouchingHash, _controller.IsCrouching);
        animator.SetBool(IsDeadHash, _health != null && _health.IsDead);
    }

    private void Fire(int trigger)
    {
        if (animator == null) return;
        animator.ResetTrigger(JumpedHash);
        animator.ResetTrigger(DashHash);
        animator.ResetTrigger(AttackHash);
        animator.ResetTrigger(HurtHash);
        animator.ResetTrigger(InteractHash);
        animator.ResetTrigger(CollectHash);
        animator.SetTrigger(trigger);
    }

    private void OnJumped() => Fire(JumpedHash);

    private void OnDashed() => Fire(DashHash);

    private void OnAttacked() => Fire(AttackHash);

    private void OnDamaged() => Fire(HurtHash);

    private void OnInteracted() => Fire(InteractHash);

    private void OnCollected() => Fire(CollectHash);
}
