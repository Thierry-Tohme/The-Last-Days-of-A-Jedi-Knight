using UnityEngine;

public enum HitResult
{
    Ignored, // dead or invulnerable; bolts pass through
    Blocked, // bolts are reflected
    Hit
}

public struct DamageInfo
{
    public float Amount;
    public Vector2 Direction; // direction the attack is travelling
    public float Knockback;
    public bool IsProjectile;
    public bool Unblockable;
    public float ExtraBlockCost; // added to the Force cost of blocking a heavy attack
    public GameObject Source;
}

public interface IDamageable
{
    HitResult TakeDamage(DamageInfo info);
}
