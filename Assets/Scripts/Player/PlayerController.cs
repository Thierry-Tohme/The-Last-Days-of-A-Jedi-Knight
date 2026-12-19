using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Movement, sprint, jump, double jump, crouch and Force Heal meditation. Also drives the Animator.</summary>
[RequireComponent(typeof(Rigidbody2D), typeof(CapsuleCollider2D), typeof(PlayerStats))]
public class PlayerController : MonoBehaviour
{
    [Header("Movement")]
    [SerializeField] float runSpeed = 5f;
    [SerializeField] float sprintSpeed = 8.5f;
    [SerializeField] float groundAcceleration = 70f;
    [SerializeField] float airAcceleration = 45f;
    [SerializeField] float attackSpeedMultiplier = 0.35f;

    [Header("Jump")]
    [SerializeField] float jumpVelocity = 14.5f;
    [SerializeField] float doubleJumpVelocity = 13f;
    [SerializeField] float doubleJumpForceCost = 15f;
    [SerializeField] float jumpCutMultiplier = 0.45f;
    [SerializeField] float coyoteTime = 0.1f;
    [SerializeField] float jumpBufferTime = 0.12f;
    [SerializeField] float maxFallSpeed = 20f;

    [Header("Ground check")]
    [SerializeField] Vector2 groundCheckOffset = new Vector2(0f, 0.1f);
    [SerializeField] float groundCheckRadius = 0.2f;

    [Header("Crouch")]
    [SerializeField] float standHeight = 1.5f;
    [SerializeField] float crouchHeight = 1f;

    [Header("Force Heal meditation")]
    [SerializeField] float healForcePerSecond = 20f;
    [SerializeField] float healHealthPerSecond = 12f;
    [SerializeField] float healMinForce = 5f;

    [Header("Damage reaction")]
    [SerializeField] float stunTime = 0.25f;

    [Header("References")]
    [SerializeField] Transform visual;
    [SerializeField] Animator animator;
    [SerializeField] GameObject doubleJumpVfx;
    [SerializeField] ParticleSystem doubleJumpBurst;
    [SerializeField] GameObject healVfx;
    [SerializeField] ParticleSystem healAura;
    [SerializeField] GameObject dustVfx;
    [SerializeField] float dustLandingSpeed = 7f;

    public bool IsGrounded { get; private set; }
    public bool IsHealing { get; private set; }
    public bool IsCrouching { get; private set; }
    public int Facing { get; private set; } = 1;
    public Animator Animator => animator;
    public Transform Visual => visual;

    /// <summary>Set by cutscenes and menus to take control away from the player.</summary>
    public bool ControlLocked { get; set; }

    /// <summary>Set by cutscenes: holds the crouching pose.</summary>
    public bool Kneeling { get; set; }

    /// <summary>False while dead, stunned, meditating or locked; combat checks this before acting.</summary>
    public bool CanAct => HasControl && !IsHealing;
    bool HasControl => !_stats.IsDead && !ControlLocked && _stun <= 0f && Time.timeScale > 0f;

    Rigidbody2D _body;
    CapsuleCollider2D _collider;
    PlayerStats _stats;
    PlayerCombat _combat;
    InputAction _moveInput, _jumpInput, _sprintInput, _crouchInput, _healInput;

    float _moveX;
    bool _sprinting, _airJumpReady, _jumpCuttable, _healArmed;
    float _stun, _coyote, _jumpBuffer, _ignoreGround, _nextHealVfx, _fallSpeed;

    void Awake()
    {
        _body = GetComponent<Rigidbody2D>();
        _collider = GetComponent<CapsuleCollider2D>();
        _stats = GetComponent<PlayerStats>();
        _combat = GetComponent<PlayerCombat>();

        InputActionMap map = InputSystem.actions.FindActionMap("Player", true);
        map.Enable();
        _moveInput = map.FindAction("Move", true);
        _jumpInput = map.FindAction("Jump", true);
        _sprintInput = map.FindAction("Sprint", true);
        _crouchInput = map.FindAction("Crouch", true);
        _healInput = map.FindAction("Heal", true);
    }

    void OnEnable()
    {
        _stats.Damaged += OnDamaged;
        _stats.Died += OnDied;
        _stats.Revived += OnRevived;
    }

    void OnDisable()
    {
        _stats.Damaged -= OnDamaged;
        _stats.Died -= OnDied;
        _stats.Revived -= OnRevived;
    }

    void Update()
    {
        if (Time.timeScale <= 0f) return;
        _stun -= Time.deltaTime;
        _jumpBuffer -= Time.deltaTime;
        _ignoreGround -= Time.deltaTime;
        _coyote = IsGrounded ? coyoteTime : _coyote - Time.deltaTime;

        UpdateHeal();

        bool canMove = CanAct;
        _moveX = canMove ? _moveInput.ReadValue<Vector2>().x : 0f;
        if (Mathf.Abs(_moveX) < 0.2f) _moveX = 0f;

        UpdateCrouch(canMove);
        if (IsCrouching) _moveX = 0f;

        _sprinting = canMove && _moveX != 0f && _sprintInput.IsPressed() && !_combat.IsBlocking && !_combat.IsAttacking;
        if (_moveX != 0f && !_combat.IsAttacking) Face(_moveX);
        if (_combat.IsBlocking) _moveX = 0f; // a guard holds its ground: he can turn, but not walk or jump

        UpdateJump(canMove && !_combat.IsBlocking);
        UpdateAnimator();
    }

    void FixedUpdate()
    {
        bool wasGrounded = IsGrounded;
        IsGrounded = _ignoreGround <= 0f &&
            Physics2D.OverlapCircle((Vector2)transform.position + groundCheckOffset, groundCheckRadius, GameLayers.GroundMask) != null;
        if (IsGrounded) _airJumpReady = true;
        if (IsGrounded && !wasGrounded && _fallSpeed > dustLandingSpeed)
        {
            Dust();
            Sfx.Play(SoundId.Land);
        }
        _fallSpeed = -_body.linearVelocity.y;

        Vector2 v = _body.linearVelocity;
        if (_stun <= 0f || _stats.IsDead)
        {
            float speed = _sprinting ? sprintSpeed : runSpeed;
            if (_combat.IsAttacking && IsGrounded) speed *= attackSpeedMultiplier;
            float acceleration = IsGrounded ? groundAcceleration : airAcceleration;
            v.x = Mathf.MoveTowards(v.x, Mathf.Sign(_moveX) * Mathf.Min(1f, Mathf.Abs(_moveX)) * speed, acceleration * Time.fixedDeltaTime);
        }
        v.y = Mathf.Max(v.y, -maxFallSpeed);
        _body.linearVelocity = v;
    }

    // ---- Jump

    void UpdateJump(bool canMove)
    {
        if (_jumpInput.WasPressedThisFrame()) _jumpBuffer = jumpBufferTime;

        if (canMove && _jumpBuffer > 0f)
        {
            if (_coyote > 0f)
            {
                if (!IsCrouching || HasHeadroom())
                {
                    Jump(jumpVelocity);
                    Dust();
                    Sfx.Play(SoundId.Jump);
                }
            }
            else if (_airJumpReady && GameManager.Instance.DoubleJumpUnlocked && _stats.TrySpendForce(doubleJumpForceCost))
            {
                _airJumpReady = false;
                Jump(doubleJumpVelocity);
                _jumpCuttable = false; // always full height: it costs Force, and a quick tap would barely lift him
                animator.SetTrigger(AnimParams.DoubleJump);
                Sfx.Play(SoundId.DoubleJump);
                if (doubleJumpVfx != null) Instantiate(doubleJumpVfx, transform.position, Quaternion.identity);
                if (doubleJumpBurst != null) doubleJumpBurst.Play();
            }
        }

        // Releasing early gives a shorter hop. First jump only.
        if (_jumpCuttable && !_jumpInput.IsPressed())
        {
            _jumpCuttable = false;
            if (_body.linearVelocity.y > 0f)
                _body.linearVelocity = new Vector2(_body.linearVelocity.x, _body.linearVelocity.y * jumpCutMultiplier);
        }
        if (_body.linearVelocity.y <= 0f && _ignoreGround <= 0f) _jumpCuttable = false;
    }

    void Jump(float velocity)
    {
        _body.linearVelocity = new Vector2(_body.linearVelocity.x, velocity);
        _jumpBuffer = _coyote = 0f;
        _ignoreGround = 0.1f; // the ground check still overlaps the floor for the first few steps
        IsGrounded = false;
        _jumpCuttable = true;
    }

    // ---- Crouch

    void UpdateCrouch(bool canMove)
    {
        bool want = canMove && IsGrounded && _crouchInput.IsPressed() && !_combat.IsBlocking && !_combat.IsAttacking;
        if (IsCrouching && !want && !HasHeadroom()) want = true;
        if (want == IsCrouching) return;
        IsCrouching = want;
        float height = want ? crouchHeight : standHeight;
        _collider.size = new Vector2(_collider.size.x, height);
        _collider.offset = new Vector2(0f, height * 0.5f);
    }

    bool HasHeadroom()
    {
        var size = new Vector2(_collider.size.x * 0.8f, standHeight - crouchHeight);
        var center = (Vector2)transform.position + Vector2.up * (crouchHeight + size.y * 0.5f);
        return Physics2D.OverlapBox(center, size, 0f, GameLayers.GroundMask) == null;
    }

    // ---- Force Heal

    void UpdateHeal()
    {
        // Needs a fresh press after running out or being interrupted, so holding the key can't flicker in and out.
        if (_healInput.WasPressedThisFrame()) _healArmed = true;

        bool held = _healInput.IsPressed() && HasControl && IsGrounded && _stats.Health < _stats.MaxHealth;
        if (!IsHealing)
        {
            if (!held || !_healArmed || _combat.IsAttacking || _stats.Force < healMinForce) return;
            IsHealing = true;
            _nextHealVfx = 0f;
            Sfx.Play(SoundId.HealStart);
            if (healAura != null) healAura.Play();
        }

        float wanted = healForcePerSecond * Time.deltaTime;
        if (!held || _stats.Force <= 0f)
        {
            StopHealing();
            return;
        }
        _stats.RestoreHealth(_stats.DrainForce(wanted) / healForcePerSecond * healHealthPerSecond);
        if (healVfx != null && Time.time >= _nextHealVfx)
        {
            _nextHealVfx = Time.time + 0.4f;
            Instantiate(healVfx, transform.position, Quaternion.identity);
        }
    }

    void StopHealing()
    {
        if (!IsHealing) return;
        IsHealing = false;
        _healArmed = false;
        if (healAura != null) healAura.Stop();
    }

    // ---- Damage reactions

    void OnDamaged(DamageInfo info)
    {
        StopHealing();
        _combat.Interrupt();
        _stun = stunTime;
        Sfx.Play(SoundId.PlayerHurt);
        animator.SetTrigger(AnimParams.Hurt);
        float side = info.Direction.x != 0f ? Mathf.Sign(info.Direction.x) : -Facing;
        _body.linearVelocity = new Vector2(side * info.Knockback, Mathf.Max(_body.linearVelocity.y, info.Knockback * 0.5f));
    }

    void OnDied()
    {
        StopHealing();
        _combat.Interrupt();
        _jumpBuffer = 0f;
        animator.SetBool(AnimParams.Dead, true);
        Sfx.Play(SoundId.PlayerDeath);
    }

    void OnRevived()
    {
        _stun = 0f;
        _body.linearVelocity = Vector2.zero;
        animator.ResetTrigger(AnimParams.Hurt);
        animator.SetBool(AnimParams.Dead, false);
    }

    /// <summary>Moves Azur instantly and clears any motion or action in progress.</summary>
    public void Teleport(Vector2 position)
    {
        StopHealing();
        _combat.Interrupt();
        _stun = _jumpBuffer = _coyote = _fallSpeed = 0f;
        _body.simulated = true;
        _body.linearVelocity = Vector2.zero;
        _body.position = position;
        transform.position = position;
    }

    // ---- Presentation

    void Dust()
    {
        if (dustVfx != null) Instantiate(dustVfx, transform.position, Quaternion.identity);
    }

    public void Face(float direction)
    {
        Facing = direction < 0f ? -1 : 1;
        visual.localScale = new Vector3(Facing, 1f, 1f);
    }

    /// <summary>Turns towards held input; lets each combo swing change direction.</summary>
    public void FaceInput()
    {
        float x = _moveInput.ReadValue<Vector2>().x;
        if (Mathf.Abs(x) > 0.2f) Face(x);
    }

    void UpdateAnimator()
    {
        animator.SetFloat(AnimParams.Speed, Mathf.Abs(_body.linearVelocity.x));
        animator.SetFloat(AnimParams.VelocityY, _body.linearVelocity.y);
        animator.SetBool(AnimParams.Grounded, IsGrounded);
        animator.SetBool(AnimParams.Sprinting, _sprinting);
        animator.SetBool(AnimParams.Crouching, IsCrouching || Kneeling);
        animator.SetBool(AnimParams.Healing, IsHealing);
        animator.SetBool(AnimParams.Blocking, _combat.IsBlocking);
        animator.SetBool(AnimParams.BlasterEquipped, _combat.BlasterEquipped);
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.green;
        Gizmos.DrawWireSphere((Vector2)transform.position + groundCheckOffset, groundCheckRadius);
    }
}
