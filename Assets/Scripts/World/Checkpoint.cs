using UnityEngine;

/// <summary>Lights up when touched and becomes the player's respawn point.</summary>
[RequireComponent(typeof(Collider2D))]
public class Checkpoint : MonoBehaviour
{
    [SerializeField] Animator animator;
    [SerializeField] RuntimeAnimatorController activeAnimation;
    [SerializeField] GameObject activateVfx;

    public bool IsActive { get; private set; }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (IsActive) return;
        var respawn = other.GetComponentInParent<PlayerRespawn>();
        if (respawn == null) return;
        IsActive = true;
        respawn.SetCheckpoint(transform.position);
        animator.runtimeAnimatorController = activeAnimation;
        if (activateVfx != null) Instantiate(activateVfx, transform.position + Vector3.up * 0.8f, Quaternion.identity);
        Sfx.Play(SoundId.Checkpoint);
    }
}
