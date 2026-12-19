using System.Collections;
using UnityEngine;

/// <summary>Keeps a medium distance, takes aim with a visible tint, then fires bolts the player can deflect.</summary>
public class RangedEnemy : EnemyBase
{
    [Header("Distance")]
    [SerializeField] float tooClose = 3.5f;
    [SerializeField] float tooFar = 7.5f;

    [Header("Shooting")]
    [SerializeField] Projectile boltPrefab;
    [SerializeField] GameObject muzzleVfx;
    [SerializeField] float damage = 8f;
    [SerializeField] float aimTime = 0.45f;
    [SerializeField] float cooldown = 1.6f;
    [SerializeField, Min(1)] int shotsPerBurst = 1;
    [SerializeField] float burstInterval = 0.22f;
    [Tooltip("Random error in degrees. Lower is more accurate.")]
    [SerializeField] float spread = 4f;
    [Tooltip("On: aims at the player's body, so crouching doesn't help. Off: fires at standing chest height.")]
    [SerializeField] bool tracksCrouch;
    [SerializeField] float maxAimAngle = 25f;

    static readonly Vector2 Muzzle = new Vector2(0.9f, 1.12f);

    float _nextAttack;

    protected override void Engage()
    {
        Vector2 d = ToPlayer;
        float distance = Mathf.Abs(d.x), side = d.x < 0f ? -1f : 1f;
        Face(side);

        if (Time.time >= _nextAttack && distance <= tooFar && HasLineOfSight())
        {
            Act(Shoot());
            return;
        }
        if (distance > tooFar) MoveX = side * chaseSpeed;
        else if (distance < tooClose) MoveX = -side * chaseSpeed; // backs away, still facing the player
    }

    IEnumerator Shoot()
    {
        Telegraph(true);
        yield return new WaitForSeconds(aimTime);
        Telegraph(false);
        for (int i = 0; i < shotsPerBurst; i++)
        {
            Animator.SetTrigger(AnimParams.Attack);
            Fire();
            yield return new WaitForSeconds(burstInterval);
        }
        _nextAttack = Time.time + cooldown;
    }

    void Fire()
    {
        Vector2 muzzle = FromBody(Muzzle);
        Vector2 aimPoint = (Vector2)Player.transform.position + Vector2.up * (tracksCrouch ? 0.7f : Muzzle.y);
        Vector2 d = aimPoint - muzzle;
        float forward = Mathf.Max(0.5f, d.x * Facing);
        float angle = Mathf.Clamp(Mathf.Atan2(d.y, forward) * Mathf.Rad2Deg, -maxAimAngle, maxAimAngle) + Random.Range(-spread, spread);
        float radians = angle * Mathf.Deg2Rad;

        Instantiate(boltPrefab, muzzle, Quaternion.identity)
            .Launch(new Vector2(Mathf.Cos(radians) * Facing, Mathf.Sin(radians)), damage, GameLayers.Player, gameObject);
        if (muzzleVfx != null) Instantiate(muzzleVfx, muzzle, Quaternion.identity);
        Sfx.Play(SoundId.EnemyShoot);
    }
}
