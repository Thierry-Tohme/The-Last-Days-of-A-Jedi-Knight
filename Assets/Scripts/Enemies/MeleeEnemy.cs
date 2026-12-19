using System.Collections;
using UnityEngine;

/// <summary>Closes in on the player, winds up with a visible tint, then strikes.</summary>
public class MeleeEnemy : EnemyBase
{
    [Header("Strike")]
    [SerializeField] float attackRange = 1.3f;
    [SerializeField] float telegraphTime = 0.35f;
    [SerializeField] float cooldown = 1f;
    [SerializeField] float damage = 10f;
    [SerializeField] float knockback = 5f;
    [SerializeField] Vector2 hitCenter = new Vector2(0.8f, 0.8f);
    [SerializeField] Vector2 hitSize = new Vector2(1.3f, 1.4f);

    const float SwingConnects = 0.17f; // third frame of the attack clip at 12 FPS

    float _nextAttack;

    protected override void Engage()
    {
        Vector2 d = ToPlayer;
        if (Mathf.Abs(d.x) > 0.1f) Face(d.x);
        if (Mathf.Abs(d.x) > attackRange)
        {
            MoveX = Mathf.Sign(d.x) * chaseSpeed;
            return;
        }
        if (Mathf.Abs(d.y) < 1.3f && Time.time >= _nextAttack) Act(Strike());
    }

    IEnumerator Strike()
    {
        Telegraph(true);
        yield return new WaitForSeconds(telegraphTime);
        Telegraph(false);
        Animator.SetTrigger(AnimParams.Attack);
        Sfx.Play(SoundId.EnemySwing);
        yield return new WaitForSeconds(SwingConnects);

        Collider2D hit = Physics2D.OverlapBox(FromBody(hitCenter), hitSize, 0f, GameLayers.PlayerMask);
        if (hit != null)
            hit.GetComponentInParent<IDamageable>()?.TakeDamage(new DamageInfo
                { Amount = damage, Direction = new Vector2(Facing, 0f), Knockback = knockback, Source = gameObject });
        yield return new WaitForSeconds(0.2f);
        _nextAttack = Time.time + cooldown;
    }
}
