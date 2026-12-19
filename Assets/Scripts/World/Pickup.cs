using System.Collections;
using UnityEngine;

/// <summary>Force Orb, Droid Memory Chip or Lightsaber Boost, either placed in a level or dropped by an enemy.</summary>
[RequireComponent(typeof(Collider2D))]
public class Pickup : MonoBehaviour
{
    public enum Kind { ForceOrb, MemoryChip, SaberBoost }

    [SerializeField] Kind kind;
    [SerializeField] float forceRestored = 25f;
    [SerializeField] GameObject collectVfx;

    bool _ready = true, _collected;

    /// <summary>Arcs to a landing spot, then becomes collectable.</summary>
    public void PopTo(Vector2 landing)
    {
        _ready = false;
        StartCoroutine(Pop(landing));
    }

    IEnumerator Pop(Vector2 landing)
    {
        Vector2 from = transform.position;
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.4f)
        {
            transform.position = Vector2.Lerp(from, landing, t) + Vector2.up * (Mathf.Sin(t * Mathf.PI) * 0.9f);
            yield return null;
        }
        transform.position = landing;
        _ready = true;
    }

    // Stay rather than Enter: the player may already be standing on the landing spot.
    void OnTriggerStay2D(Collider2D other)
    {
        if (!_ready || _collected) return;
        var player = other.GetComponentInParent<PlayerStats>();
        if (player == null || player.IsDead) return;

        _collected = true;
        switch (kind)
        {
            case Kind.ForceOrb:
                GameManager.Instance.AddForceOrb();
                player.RestoreForce(forceRestored);
                Sfx.Play(SoundId.PickupOrb);
                break;
            case Kind.MemoryChip:
                GameManager.Instance.AddMemoryChip();
                Sfx.Play(SoundId.PickupChip);
                break;
            case Kind.SaberBoost:
                player.GetComponent<PlayerCombat>().ActivateSaberBoost();
                Sfx.Play(SoundId.PickupBoost);
                break;
        }
        if (collectVfx != null) Instantiate(collectVfx, transform.position, Quaternion.identity);
        Destroy(gameObject);
    }
}
