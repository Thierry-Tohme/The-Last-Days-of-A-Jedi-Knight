using System.Collections;
using UnityEngine;

/// <summary>
/// Shared enemy behaviour: patrol, noticing the player, taking damage, drops and death. Death is permanent.
/// Subclasses decide how to fight in <see cref="Engage"/>.
/// </summary>
[RequireComponent(typeof(Rigidbody2D), typeof(Collider2D))]
public abstract class EnemyBase : MonoBehaviour, IDamageable
{
    [Header("Stats")]
    [SerializeField] float maxHealth = 60f;
    [SerializeField] float patrolSpeed = 1.2f;
    [SerializeField] protected float chaseSpeed = 2.4f;

    [Header("Awareness")]
    [SerializeField] float patrolDistance = 2.5f;
    [SerializeField] float detectRange = 9f;
    [SerializeField] float detectHeight = 3.5f;
    [SerializeField] float forgetTime = 3f;

    [Header("Damage reaction")]
    [SerializeField] float staggerTime = 0.25f;
    [Tooltip("After staggering, hits can't interrupt this enemy again for this long.")]
    [SerializeField] float staggerCooldown;

    [Header("Drops")]
    [SerializeField] Pickup guaranteedDrop;
    [SerializeField] Pickup chanceDrop;
    [SerializeField, Range(0f, 1f)] float dropChance = 0.35f;

    [Header("References")]
    [SerializeField] Transform visual;
    [SerializeField] Animator animator;
    [SerializeField] SpriteRenderer sprite;
    [SerializeField] GameObject deathVfx;
    [SerializeField] SoundId deathSound = SoundId.DroidDeath;

    static readonly Color TelegraphTint = new Color(1f, 0.55f, 0.4f);

    public float Health { get; private set; }
    public bool IsDead { get; private set; }
    public bool IsAlerted { get; private set; }
    public int Facing { get; private set; } = -1;

    protected PlayerStats Player { get; private set; }
    protected Animator Animator => animator;
    protected bool Busy { get; private set; }

    /// <summary>Horizontal speed wanted this frame; walls and ledges still stop it.</summary>
    protected float MoveX { get; set; }
    protected Vector2 ToPlayer => Player.transform.position - transform.position;

    Rigidbody2D _body;
    Vector2 _home, _lastSafeSpot;
    float _stun, _nextStagger, _forgetAt, _patrolWaitUntil;
    int _patrolSide = 1;

    protected virtual void Awake()
    {
        _body = GetComponent<Rigidbody2D>();
        Health = maxHealth;
        _home = _lastSafeSpot = transform.position;
    }

    void Start()
    {
        Player = FindFirstObjectByType<PlayerStats>();
        GameManager.Instance.RegisterEnemy(this);
        Face(-1);
    }

    void OnDestroy()
    {
        if (GameManager.Exists) GameManager.Instance.ForgetEnemy(this);
    }

    void Update()
    {
        if (IsDead) return;
        _stun -= Time.deltaTime;
        MoveX = 0f;
        UpdateAwareness();
        if (_stun <= 0f && !Busy)
        {
            if (IsAlerted) Engage();
            else Patrol();
        }
        if (MoveX != 0f && !CanWalk(Mathf.Sign(MoveX))) MoveX = 0f;
        animator.SetFloat(AnimParams.Speed, Mathf.Abs(MoveX));
    }

    void FixedUpdate()
    {
        bool grounded = Physics2D.OverlapCircle((Vector2)transform.position + Vector2.up * 0.1f, 0.2f, GameLayers.GroundMask) != null;
        if (grounded && CanWalk(1f) && CanWalk(-1f)) _lastSafeSpot = transform.position;

        // While stunned or dead, friction-like braking lets knockback play out.
        float acceleration = IsDead || _stun > 0f ? 18f : 40f;
        Vector2 v = _body.linearVelocity;
        v.x = Mathf.MoveTowards(v.x, IsDead ? 0f : MoveX, acceleration * Time.fixedDeltaTime);
        _body.linearVelocity = v;
    }

    /// <summary>Called every frame while aware of the player and free to act.</summary>
    protected abstract void Engage();

    // ---- Awareness and movement

    void UpdateAwareness()
    {
        if (Player == null || Player.IsDead)
        {
            IsAlerted = false;
            return;
        }
        Vector2 d = ToPlayer;
        // Alerted enemies see a little further, so stepping back one pace doesn't lose them.
        float range = IsAlerted ? detectRange * 1.3f : detectRange;
        bool sees = Mathf.Abs(d.x) < range && Mathf.Abs(d.y) < detectHeight && HasLineOfSight();
        if (sees)
        {
            IsAlerted = true;
            _forgetAt = Time.time + forgetTime;
        }
        else if (Time.time > _forgetAt) IsAlerted = false;
    }

    protected bool HasLineOfSight() =>
        !Physics2D.Linecast((Vector2)transform.position + Vector2.up, (Vector2)Player.transform.position + Vector2.up * 0.8f, GameLayers.GroundMask);

    void Patrol()
    {
        if (Time.time < _patrolWaitUntil || patrolDistance <= 0f) return;
        float dx = _home.x + _patrolSide * patrolDistance - transform.position.x;
        if (Mathf.Abs(dx) < 0.1f || !CanWalk(Mathf.Sign(dx)))
        {
            _patrolSide = -_patrolSide;
            _patrolWaitUntil = Time.time + 0.8f;
            return;
        }
        Face(dx);
        MoveX = Mathf.Sign(dx) * patrolSpeed;
    }

    protected bool CanWalk(float direction)
    {
        Vector2 feet = transform.position;
        bool wall = Physics2D.Raycast(feet + Vector2.up * 0.5f, new Vector2(direction, 0f), 0.6f, GameLayers.GroundMask);
        bool floor = Physics2D.Raycast(feet + new Vector2(direction * 0.6f, 0.2f), Vector2.down, 0.9f, GameLayers.GroundMask);
        return floor && !wall;
    }

    protected void Face(float direction)
    {
        Facing = direction < 0f ? -1 : 1;
        visual.localScale = new Vector3(Facing, 1f, 1f);
    }

    // ---- Attacks

    /// <summary>Runs an attack. Movement and decisions wait until it ends or a stagger cancels it.</summary>
    protected void Act(IEnumerator attack)
    {
        Busy = true;
        StartCoroutine(Run(attack));
    }

    IEnumerator Run(IEnumerator attack)
    {
        while (attack.MoveNext()) yield return attack.Current;
        Busy = false;
    }

    protected void Telegraph(bool on) => sprite.color = on ? TelegraphTint : Color.white;

    protected Vector2 FromBody(Vector2 offset) => (Vector2)transform.position + new Vector2(offset.x * Facing, offset.y);

    void CancelAttack()
    {
        StopAllCoroutines();
        Busy = false;
        Telegraph(false);
        animator.ResetTrigger(AnimParams.Attack);
    }

    // ---- Damage and death

    public HitResult TakeDamage(DamageInfo info)
    {
        if (IsDead) return HitResult.Ignored;
        Health -= info.Amount;
        IsAlerted = true;
        _forgetAt = Time.time + forgetTime;
        if (Health <= 0f)
        {
            Die(info.Direction.x * info.Knockback);
            return HitResult.Hit;
        }

        Sfx.Play(SoundId.EnemyHurt);
        if (Time.time >= _nextStagger)
        {
            _nextStagger = Time.time + staggerCooldown;
            CancelAttack();
            _stun = staggerTime;
            animator.SetTrigger(AnimParams.Hurt);
            _body.linearVelocity = new Vector2(Mathf.Sign(info.Direction.x) * info.Knockback, _body.linearVelocity.y);
        }
        return HitResult.Hit;
    }

    /// <summary>Kills outright, e.g. when knocked into a pit. Still counts as defeated and still drops its loot.</summary>
    public void Kill()
    {
        if (!IsDead) Die(0f);
    }

    void Die(float push)
    {
        IsDead = true;
        Health = 0f;
        CancelAttack();
        animator.SetBool(AnimParams.Dead, true);
        _body.linearVelocity = new Vector2(push, _body.linearVelocity.y);
        Sfx.Play(deathSound);
        DropLoot();
        GameManager.Instance.EnemyDefeated(this);
        StartCoroutine(Corpse());
    }

    void DropLoot()
    {
        // Land on the last safe ground, so required chips can't be lost down a pit.
        if (guaranteedDrop != null) Drop(guaranteedDrop, 0f);
        if (chanceDrop != null && Random.value < dropChance) Drop(chanceDrop, guaranteedDrop != null ? 0.7f : 0f);
    }

    void Drop(Pickup prefab, float spacing) =>
        Instantiate(prefab, transform.position + Vector3.up * 0.8f, Quaternion.identity)
            .PopTo(_lastSafeSpot + new Vector2(spacing, 0.55f));

    IEnumerator Corpse()
    {
        yield return new WaitForSeconds(0.35f);
        if (deathVfx != null) Instantiate(deathVfx, transform.position + Vector3.up * 0.4f, Quaternion.identity);
        yield return new WaitForSeconds(1.5f);
        for (float t = 0f; t < 0.5f; t += Time.deltaTime)
        {
            sprite.color = new Color(1f, 1f, 1f, 1f - t / 0.5f);
            yield return null;
        }
        Destroy(gameObject);
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireCube(transform.position, new Vector3(detectRange * 2f, detectHeight * 2f));
        Vector3 home = Application.isPlaying ? (Vector3)_home : transform.position;
        Gizmos.color = Color.cyan;
        Gizmos.DrawLine(home + Vector3.left * patrolDistance, home + Vector3.right * patrolDistance);
    }
}
