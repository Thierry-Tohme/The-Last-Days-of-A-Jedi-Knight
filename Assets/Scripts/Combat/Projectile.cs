using UnityEngine;

/// <summary>Blaster bolt for either side. A blocked bolt changes sides and flies back at whoever fired it.</summary>
[RequireComponent(typeof(Rigidbody2D), typeof(Collider2D))]
public class Projectile : MonoBehaviour
{
    [SerializeField] float speed = 16f;
    [SerializeField] float lifetime = 3f;
    [SerializeField] float knockback = 3f;
    [SerializeField] float reflectedDamageMultiplier = 1.5f;
    [SerializeField] RuntimeAnimatorController reflectedAnimation;
    [SerializeField] GameObject impactVfx;

    Rigidbody2D _body;
    Vector2 _direction;
    float _damage;
    int _targetLayer;
    GameObject _source;
    bool _spent;

    void Awake() => _body = GetComponent<Rigidbody2D>();

    /// <param name="targetLayer">GameLayers.Enemy for the player's bolts, GameLayers.Player for enemy bolts.</param>
    public void Launch(Vector2 direction, float damage, int targetLayer, GameObject source)
    {
        _damage = damage;
        _targetLayer = targetLayer;
        _source = source;
        SetDirection(direction);
        Destroy(gameObject, lifetime);
    }

    void SetDirection(Vector2 direction)
    {
        _direction = direction.normalized;
        _body.linearVelocity = _direction * speed;
        transform.right = _direction;
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (_spent) return;
        if (other.gameObject.layer == GameLayers.Ground && !other.isTrigger)
        {
            Impact();
            return;
        }
        if (other.gameObject.layer != _targetLayer) return;

        var victim = other.GetComponentInParent<IDamageable>();
        if (victim == null) return;
        HitResult result = victim.TakeDamage(new DamageInfo
        {
            Amount = _damage, Direction = _direction, Knockback = knockback, IsProjectile = true, Source = _source
        });
        if (result == HitResult.Hit) Impact();
        else if (result == HitResult.Blocked) Reflect(other.attachedRigidbody != null ? other.attachedRigidbody.gameObject : other.gameObject);
    }

    void Reflect(GameObject newOwner)
    {
        Vector2 back = -_direction;
        if (_source != null)
        {
            var shooter = _source.GetComponentInChildren<Collider2D>();
            if (shooter != null && shooter.enabled) back = (Vector2)shooter.bounds.center - _body.position;
        }
        _targetLayer = _targetLayer == GameLayers.Player ? GameLayers.Enemy : GameLayers.Player;
        _source = newOwner;
        _damage *= reflectedDamageMultiplier;
        var animator = GetComponentInChildren<Animator>();
        if (animator != null && reflectedAnimation != null) animator.runtimeAnimatorController = reflectedAnimation;
        SetDirection(back);
        Sfx.Play(SoundId.BoltDeflect);
    }

    void Impact()
    {
        _spent = true;
        Sfx.Play(SoundId.BoltImpact);
        if (impactVfx != null) Instantiate(impactVfx, transform.position, Quaternion.identity);
        Destroy(gameObject);
    }
}
