using UnityEngine;

/// <summary>Hashed Animator parameter names shared by the Animator Controllers and gameplay code.</summary>
public static class AnimParams
{
    // Locomotion
    public static readonly int Speed = Animator.StringToHash("Speed");
    public static readonly int VelocityY = Animator.StringToHash("VelocityY");
    public static readonly int Grounded = Animator.StringToHash("Grounded");
    public static readonly int Sprinting = Animator.StringToHash("Sprinting");
    public static readonly int Crouching = Animator.StringToHash("Crouching");

    // Held states
    public static readonly int Blocking = Animator.StringToHash("Blocking");
    public static readonly int Healing = Animator.StringToHash("Healing");
    public static readonly int BlasterEquipped = Animator.StringToHash("BlasterEquipped");
    public static readonly int SaberOff = Animator.StringToHash("SaberOff");
    public static readonly int Dead = Animator.StringToHash("Dead");
    public static readonly int Choked = Animator.StringToHash("Choked");
    public static readonly int Choking = Animator.StringToHash("Choking");

    // One-shot triggers
    public static readonly int DoubleJump = Animator.StringToHash("DoubleJump");
    public static readonly int Attack1 = Animator.StringToHash("Attack1");
    public static readonly int Attack2 = Animator.StringToHash("Attack2");
    public static readonly int Attack3 = Animator.StringToHash("Attack3");
    public static readonly int Deflect = Animator.StringToHash("Deflect");
    public static readonly int Shoot = Animator.StringToHash("Shoot");
    public static readonly int Hurt = Animator.StringToHash("Hurt");
    public static readonly int Attack = Animator.StringToHash("Attack");
    public static readonly int ForcePush = Animator.StringToHash("ForcePush");
    public static readonly int Taunt = Animator.StringToHash("Taunt");
}
