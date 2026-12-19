using UnityEngine;

/// <summary>Place below pits. Sends the player to the last checkpoint for some health, and kills enemies that fall in.</summary>
[RequireComponent(typeof(Collider2D))]
public class KillZone : MonoBehaviour
{
    [SerializeField] float healthPenalty = 15f;

    void OnTriggerEnter2D(Collider2D other)
    {
        var respawn = other.GetComponentInParent<PlayerRespawn>();
        if (respawn != null)
        {
            respawn.FallIntoPit(healthPenalty);
            return;
        }
        var enemy = other.GetComponentInParent<EnemyBase>();
        if (enemy != null) enemy.Kill();
    }
}
