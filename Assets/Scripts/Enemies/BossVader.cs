using System;
using System.Collections;
using UnityEngine;
using Random = UnityEngine.Random;

/// <summary>
/// The unbeatable final boss. Damage only dents the bar, which refills. Once the fight has lasted long
/// enough, however much health the player has left, the scripted Force Choke plays and <see cref="FinaleCompleted"/> is raised.
/// </summary>
[RequireComponent(typeof(Rigidbody2D), typeof(Collider2D))]
public class BossVader : MonoBehaviour, IDamageable
{
    [Header("Fight")]
    [SerializeField] bool startWhenPlayerNear = true;
    [SerializeField] float startRange = 11f;
    [SerializeField] float walkSpeed = 2.8f;
    [SerializeField] Vector2 pauseBetweenAttacks = new Vector2(0.5f, 0.9f);
    [SerializeField, Range(0f, 1f)] float blockChance = 0.65f;

    [Header("Holding back")]
    [Tooltip("He stops attacking once the player's health is this low...")]
    [SerializeField] float spareAtHealth = 10f;
    [Tooltip("...and starts again once it is above this.")]
    [SerializeField] float resumeAboveHealth = 25f;
    [Tooltip("Meanwhile he keeps following, and stops this far away.")]
    [SerializeField] float followDistance = 2.2f;

    [Header("Health bar (never empties)")]
    [SerializeField] float maxHealth = 500f;
    [SerializeField, Range(0f, 1f)] float lowestShown = 0.4f;
    [SerializeField] float recoverPerSecond = 12f;

    [Header("Saber combo")]
    [SerializeField] float comboRange = 2.6f;
    [SerializeField] float comboDamage = 12f;
    [SerializeField] float comboKnockback = 4f;
    [SerializeField] float comboExtraBlockCost = 5f;
    [SerializeField] float lungeSpeed = 5f;
    [SerializeField] float lungeStopDistance = 1.4f;

    [Header("Force push")]
    [SerializeField] float pushRange = 5f;
    [SerializeField] float pushDamage = 5f;
    [SerializeField] float pushKnockback = 15f;
    [SerializeField] float pushCooldown = 5f;

    [Header("Saber throw")]
    [SerializeField] ThrownSaber saberPrefab;
    [SerializeField] float throwDamage = 15f;
    [SerializeField] float throwDistance = 9f;
    [SerializeField] float throwCooldown = 6f;

    [Header("Scripted ending")]
    [Tooltip("Seconds of fighting before the choke, counted from the end of his entrance. Nothing else triggers it.")]
    [SerializeField] float survivalTime = 72f;
    [SerializeField] float chokeDistance = 2.6f;
    [Tooltip("How long the choke takes to drain all of Azur's health.")]
    [SerializeField] float chokeTime = 4.5f;
    [Tooltip("How long he is held at zero health before the screen fades.")]
    [SerializeField] float emptyHoldTime = 0.8f;

    [Header("References")]
    [SerializeField] Transform visual;
    [SerializeField] Animator animator;
    [SerializeField] SpriteRenderer sprite;
    [SerializeField] GameObject pushVfx;
    [SerializeField] GameObject chokeVfx;

    static readonly Color TelegraphTint = new Color(1f, 0.6f, 0.6f);

    public bool FightStarted { get; private set; }
    public bool FinaleStarted { get; private set; }
    public float Health01 => _health / maxHealth;
    public float FightTime { get; private set; }

    /// <summary>True while he holds back so a badly hurt player can recover. Nothing of his can hurt them meanwhile.</summary>
    public bool Sparing { get; private set; }

    /// <summary>Raised when the choke ends, with the player still held. Phase 4 fades out from here.</summary>
    public event Action FinaleCompleted;

    Rigidbody2D _body;
    PlayerStats _stats;
    PlayerController _player;
    ThrownSaber _saber;
    float _health, _moveX, _blockUntil, _nextPush, _nextThrow;
    int _facing = -1;
    bool _attacking;

    void Awake()
    {
        _body = GetComponent<Rigidbody2D>();
        _health = maxHealth;
    }

    void Start()
    {
        _stats = FindFirstObjectByType<PlayerStats>();
        _player = _stats != null ? _stats.GetComponent<PlayerController>() : null;
        Face(-1);
    }

    public void StartFight()
    {
        if (FightStarted || _player == null) return;
        FightStarted = true;
        _stats.CannotDie = true; // hits stop at 1 health: the choke ends this fight, not the Game Over screen
        _nextThrow = Time.time + 3f;
        StartCoroutine(Brain());
    }

    void Update()
    {
        _health = Mathf.Min(maxHealth, _health + recoverPerSecond * (FinaleStarted ? 10f : 1f) * Time.deltaTime);
        animator.SetBool(AnimParams.Grounded, true);
        animator.SetFloat(AnimParams.Speed, Mathf.Abs(_moveX));
        animator.SetBool(AnimParams.Blocking, !FinaleStarted && Time.time < _blockUntil);
        if (_player == null) return;

        if (!FightStarted)
        {
            if (startWhenPlayerNear && Mathf.Abs(DistanceX()) < startRange) StartFight();
            return;
        }
        if (FinaleStarted) return;
        if (_stats.Health <= spareAtHealth) Sparing = true;
        else if (_stats.Health > resumeAboveHealth) Sparing = false;
        FightTime += Time.deltaTime;
        if (FightTime >= survivalTime) BeginFinale();
    }

    void FixedUpdate() => _body.linearVelocity = new Vector2(_moveX, _body.linearVelocity.y);

    // ---- Decisions

    IEnumerator Brain()
    {
        FacePlayer();
        animator.SetTrigger(AnimParams.Taunt);
        yield return new WaitForSeconds(0.8f);

        while (true)
        {
            FacePlayer();
            float distance = Mathf.Abs(DistanceX());
            if (Sparing)
            {
                // Sets off a little later than he stops, so he doesn't stutter at the edge.
                bool walk = distance > (_moveX != 0f ? followDistance : followDistance + 0.5f);
                _moveX = walk ? _facing * walkSpeed : 0f;
                yield return null;
                continue;
            }
            IEnumerator attack = null;
            if (distance <= comboRange)
                attack = Time.time >= _nextPush && Random.value < 0.35f ? Push() : Combo();
            else if (distance <= pushRange && Time.time >= _nextPush && Random.value < 0.5f * Time.deltaTime)
                attack = Push();
            else if (distance > 4f && Time.time >= _nextThrow)
                attack = Throw();

            if (attack == null)
            {
                _moveX = _facing * walkSpeed;
                yield return null;
                continue;
            }

            _moveX = 0f;
            _attacking = true;
            while (attack.MoveNext()) yield return attack.Current;
            _attacking = false;
            _moveX = 0f;
            yield return new WaitForSeconds(Random.Range(pauseBetweenAttacks.x, pauseBetweenAttacks.y));
        }
    }

    IEnumerator Combo()
    {
        sprite.color = TelegraphTint;
        yield return new WaitForSeconds(0.3f);
        sprite.color = Color.white;

        int swings = Random.Range(2, 4);
        for (int i = 0; i < swings && !Sparing; i++)
        {
            FacePlayer();
            animator.SetTrigger(AnimParams.Attack);
            Sfx.Play(SoundId.BossSwing);
            for (float t = 0f; t < 0.25f; t += Time.deltaTime) // blade comes down on the fourth frame
            {
                _moveX = DistanceX() * _facing > lungeStopDistance ? _facing * lungeSpeed : 0f;
                yield return null;
            }
            _moveX = 0f;
            HitPlayer(new Vector2(1.3f, 1.1f), new Vector2(2.2f, 2.2f), new DamageInfo
            {
                Amount = comboDamage, Knockback = comboKnockback, ExtraBlockCost = comboExtraBlockCost
            });
            yield return new WaitForSeconds(0.2f);
        }
    }

    IEnumerator Push()
    {
        _nextPush = Time.time + pushCooldown;
        sprite.color = TelegraphTint;
        yield return new WaitForSeconds(0.25f);
        sprite.color = Color.white;
        if (Sparing) yield break;
        FacePlayer();
        animator.SetTrigger(AnimParams.ForcePush);
        yield return new WaitForSeconds(0.17f);
        Sfx.Play(SoundId.BossForcePush);
        if (pushVfx != null)
            Instantiate(pushVfx, FromBody(new Vector2(1f, 1.4f)), Quaternion.Euler(0f, 0f, _facing > 0 ? 0f : 180f));
        HitPlayer(new Vector2(pushRange * 0.5f, 1.2f), new Vector2(pushRange, 2.6f), new DamageInfo
        {
            Amount = pushDamage, Knockback = pushKnockback, Unblockable = true
        });
        yield return new WaitForSeconds(0.3f);
    }

    IEnumerator Throw()
    {
        sprite.color = TelegraphTint;
        yield return new WaitForSeconds(0.35f);
        sprite.color = Color.white;
        if (Sparing) yield break;
        FacePlayer();
        animator.SetBool(AnimParams.Choking, true); // arm out, no saber in hand: doubles as the throwing pose
        _saber = Instantiate(saberPrefab, FromBody(new Vector2(1f, 1f)), Quaternion.identity);
        _saber.Throw(this, _facing, throwDistance, throwDamage);
        while (_saber != null) yield return null;
        animator.SetBool(AnimParams.Choking, false);
        _nextThrow = Time.time + throwCooldown;
    }

    /// <summary>Where a thrown saber returns to.</summary>
    public Vector2 Hand => FromBody(new Vector2(0.8f, 1.2f));

    void HitPlayer(Vector2 center, Vector2 size, DamageInfo info)
    {
        if (Sparing) return;
        Collider2D hit = Physics2D.OverlapBox(FromBody(center), size, 0f, GameLayers.PlayerMask);
        if (hit == null) return;
        info.Direction = new Vector2(_facing, 0f);
        info.Source = gameObject;
        _stats.TakeDamage(info);
    }

    // ---- Being hit

    public HitResult TakeDamage(DamageInfo info)
    {
        if (!FightStarted) StartFight();
        if (FinaleStarted) return HitResult.Ignored;

        bool inFront = info.Direction.x * _facing <= 0f;
        bool guarding = Time.time < _blockUntil;
        if (!_attacking && inFront && (guarding || Random.value < blockChance))
        {
            _blockUntil = Time.time + 0.4f;
            return HitResult.Blocked;
        }
        _health = Mathf.Max(maxHealth * lowestShown, _health - info.Amount);
        Sfx.Play(SoundId.EnemyHurt);
        return HitResult.Hit;
    }

    // ---- Finale

    void BeginFinale()
    {
        FinaleStarted = true;
        StopAllCoroutines();
        if (_saber != null) Destroy(_saber.gameObject);
        _attacking = false;
        _moveX = 0f;
        sprite.color = Color.white;
        foreach (int trigger in new[] { AnimParams.Attack, AnimParams.ForcePush, AnimParams.Taunt }) animator.ResetTrigger(trigger);
        animator.SetBool(AnimParams.Choking, false);
        StartCoroutine(Finale());
    }

    IEnumerator Finale()
    {
        _player.ControlLocked = true;
        _player.GetComponent<PlayerCombat>().Interrupt();

        // Let Azur land, then close in to choking distance.
        for (float t = 0f; t < 2f && !_player.IsGrounded; t += Time.deltaTime) yield return null;
        for (float t = 0f; t < 4f; t += Time.deltaTime)
        {
            FacePlayer();
            float gap = Mathf.Abs(DistanceX()) - chokeDistance;
            if (Mathf.Abs(gap) < 0.1f || gap < 0f && t > 0.6f) break;
            _moveX = Mathf.Sign(gap) * _facing * walkSpeed * 1.3f;
            yield return null;
        }
        _moveX = 0f;
        FacePlayer();
        _player.Face(-_facing);
        yield return new WaitForSeconds(0.3f);

        animator.SetBool(AnimParams.Choking, true);
        _player.Animator.ResetTrigger(AnimParams.Hurt);
        _player.Animator.SetBool(AnimParams.Choked, true);
        Sfx.Play(SoundId.ForceChoke);
        Rigidbody2D victim = _player.GetComponent<Rigidbody2D>();
        victim.simulated = false;
        Vector3 from = _player.transform.position;
        GameObject aura = chokeVfx != null ? Instantiate(chokeVfx, _player.transform) : null;
        if (aura != null) aura.transform.localPosition = new Vector3(-0.1f * _player.Facing, 1.55f, 0f); // at the throat of the lifted pose

        float healthAtStart = _stats.Health;
        for (float t = 0f; t < chokeTime; t += Time.deltaTime)
        {
            float lift = Mathf.SmoothStep(0f, 0.8f, t / 1.2f);
            _player.transform.position = from + Vector3.up * lift;
            _stats.DrainHealthTo(Mathf.Lerp(healthAtStart, 0f, t / chokeTime));
            yield return null;
        }
        _stats.DrainHealthTo(0f);
        yield return new WaitForSeconds(emptyHoldTime);
        FinaleCompleted?.Invoke();
    }

    // ---- Helpers

    float DistanceX() => _player.transform.position.x - transform.position.x;

    void FacePlayer()
    {
        float dx = DistanceX();
        if (Mathf.Abs(dx) > 0.2f) Face(dx);
    }

    void Face(float direction)
    {
        _facing = direction < 0f ? -1 : 1;
        visual.localScale = new Vector3(_facing, 1f, 1f);
    }

    Vector2 FromBody(Vector2 offset) => (Vector2)transform.position + new Vector2(offset.x * _facing, offset.y);
}
