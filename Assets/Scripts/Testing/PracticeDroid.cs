using System.Collections;
using UnityEngine;

/// <summary>Stationary target for testing player combat. Phase 3's real enemies replace it.</summary>
public class PracticeDroid : MonoBehaviour, IDamageable
{
    public enum Behaviour { Passive, Shooter, Striker }

    [SerializeField] Behaviour behaviour;
    [SerializeField] float maxHealth = 100f;
    [SerializeField] float interval = 2f;
    [SerializeField] float range = 9f;
    [SerializeField] float damage = 10f;
    [SerializeField] Projectile boltPrefab;
    [SerializeField] Transform visual;
    [SerializeField] Animator animator;

    public float Health { get; private set; }

    Collider2D _collider;
    PlayerStats _player;
    float _nextAttack;
    int _facing = -1;

    void Start()
    {
        _collider = GetComponent<Collider2D>();
        _player = FindFirstObjectByType<PlayerStats>();
        Health = maxHealth;
        _nextAttack = Time.time + interval;
    }

    void Update()
    {
        if (Health <= 0f || _player == null || _player.IsDead) return;
        Vector2 toPlayer = _player.transform.position - transform.position;
        _facing = toPlayer.x < 0f ? -1 : 1;
        visual.localScale = new Vector3(_facing, 1f, 1f);
        if (behaviour == Behaviour.Passive || Time.time < _nextAttack) return;
        if (Mathf.Abs(toPlayer.x) > range || Mathf.Abs(toPlayer.y) > 1.5f) return;
        _nextAttack = Time.time + interval;
        StartCoroutine(Attack());
    }

    IEnumerator Attack()
    {
        animator.SetTrigger(AnimParams.Attack);
        yield return new WaitForSeconds(behaviour == Behaviour.Shooter ? 0.08f : 0.17f);
        if (Health <= 0f) yield break;

        var forward = new Vector2(_facing, 0f);
        Vector2 origin = (Vector2)transform.position + forward * 0.9f;
        if (behaviour == Behaviour.Shooter)
        {
            Instantiate(boltPrefab, origin + Vector2.up * 1.12f, Quaternion.identity)
                .Launch(forward, damage, GameLayers.Player, gameObject);
            yield break;
        }
        Collider2D hit = Physics2D.OverlapBox(origin + Vector2.up * 0.8f, new Vector2(1.2f, 1.2f), 0f, GameLayers.PlayerMask);
        if (hit != null)
            hit.GetComponentInParent<IDamageable>()?.TakeDamage(new DamageInfo
                { Amount = damage, Direction = forward, Knockback = 5f, Source = gameObject });
    }

    public HitResult TakeDamage(DamageInfo info)
    {
        if (Health <= 0f) return HitResult.Ignored;
        Health -= info.Amount;
        if (Health > 0f) animator.SetTrigger(AnimParams.Hurt);
        else
        {
            _collider.enabled = false;
            animator.SetBool(AnimParams.Dead, true);
        }
        return HitResult.Hit;
    }

    /// <summary>Only for the automated Phase 2 test, which needs the same droid twice. Nothing in play calls it.</summary>
    public void ReviveForTest()
    {
        Health = maxHealth;
        _collider.enabled = true;
        animator.SetBool(AnimParams.Dead, false);
    }
}
