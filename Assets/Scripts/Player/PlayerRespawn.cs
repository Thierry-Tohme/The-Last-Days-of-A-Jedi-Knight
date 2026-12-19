using UnityEngine;

/// <summary>Remembers the last checkpoint and returns Azur to it after a fall or a retry.</summary>
[RequireComponent(typeof(PlayerController), typeof(PlayerStats))]
public class PlayerRespawn : MonoBehaviour
{
    [SerializeField] float invulnerableAfterFall = 1.5f;

    public Vector2 Point { get; private set; }

    PlayerController _controller;
    PlayerStats _stats;

    void Awake()
    {
        _controller = GetComponent<PlayerController>();
        _stats = GetComponent<PlayerStats>();
        Point = transform.position;
    }

    public void SetCheckpoint(Vector2 point) => Point = point;

    /// <summary>Costs some health and returns to the checkpoint. If that was the last of it, Azur dies instead.</summary>
    public void FallIntoPit(float healthPenalty)
    {
        if (_stats.IsDead) return;
        Sfx.Play(SoundId.PitFall);
        _stats.LoseHealth(healthPenalty);
        if (_stats.IsDead)
        {
            GetComponent<Rigidbody2D>().simulated = false; // stay put until revived
            return;
        }
        ReturnToCheckpoint();
        _stats.MakeInvulnerable(invulnerableAfterFall);
    }

    /// <summary>Full meters at the last checkpoint. Defeated enemies stay defeated.</summary>
    public void ReviveAtCheckpoint()
    {
        ReturnToCheckpoint();
        _stats.Revive();
    }

    void ReturnToCheckpoint()
    {
        _controller.Teleport(Point);
        Camera main = Camera.main;
        if (main != null && main.TryGetComponent(out CameraFollow2D follow)) follow.SnapToTarget();
    }
}
