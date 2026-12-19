using UnityEngine;

/// <summary>Hurts the player on contact and bounces them up. Repeats while touching, limited by the player's invulnerability.</summary>
[RequireComponent(typeof(Collider2D))]
public class Spikes : MonoBehaviour
{
    [SerializeField] float damage = 15f;
    [SerializeField] float bounce = 9f;

    void OnTriggerStay2D(Collider2D other)
    {
        var player = other.GetComponentInParent<PlayerStats>();
        if (player == null) return;
        float side = Mathf.Sign(player.transform.position.x - transform.position.x);
        HitResult result = player.TakeDamage(new DamageInfo
        {
            Amount = damage, Unblockable = true, Direction = new Vector2(side, 0f), Knockback = 4f, Source = gameObject
        });
        if (result != HitResult.Hit || player.IsDead) return;
        Rigidbody2D body = other.attachedRigidbody;
        body.linearVelocity = new Vector2(body.linearVelocity.x, bounce);
    }
}
