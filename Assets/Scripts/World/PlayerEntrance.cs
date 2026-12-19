using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// Opening of the final level: Force light gathers in the dark hall, then Azur drops in, lands kneeling and rises.
/// </summary>
public class PlayerEntrance : Entrance
{
    [Header("Timing")]
    [SerializeField] float gatherTime = 1.3f;
    [SerializeField] float dropHeight = 6f;
    [SerializeField] float kneelTime = 1.1f;

    public bool Finished { get; private set; }

    SpriteRenderer _azur;
    Vector2 _spot;

    protected override void Awake()
    {
        base.Awake();
        MusicManager.HeldBy = this; // the level's music starts as Azur appears
    }

    /// <summary>Hides Azur and darkens the hall. Called before the level fades in.</summary>
    public void Prepare(PlayerController player)
    {
        _spot = player.transform.position;
        _azur = player.Visual.GetComponent<SpriteRenderer>();
        _azur.enabled = false;
        Brightness = dimmed;
    }

    public IEnumerator Play(PlayerController player, Func<bool> skip)
    {
        PlaySound(SoundId.AzurEntrance);
        bool skipped = false;
        float next = 0f;
        for (float t = 0f; t < gatherTime && !(skipped = skip()); t += Time.deltaTime)
        {
            if (t >= next)
            {
                next += 0.12f;
                Fx(gatherVfx, _spot + Vector2.up);
            }
            yield return null;
        }

        if (skipped) FadeOutSound(0.3f); // the rest would no longer match

        View.enabled = false; // hold the shot instead of chasing him up and down
        player.Teleport(_spot + Vector2.up * dropHeight);
        _azur.enabled = true;
        MusicManager.HeldBy = null;
        yield return new WaitForFixedUpdate(); // the ground check needs a physics step to notice he has moved
        yield return new WaitForFixedUpdate();
        for (float t = 0f; t < 2f && !player.IsGrounded; t += Time.deltaTime) yield return null;
        View.enabled = true;

        player.Kneeling = true;
        Impact(player.transform.position, 2.5f, 0.35f);
        yield return new WaitForSeconds(kneelTime);
        player.Kneeling = false;
        yield return new WaitForSeconds(0.4f);
        Finished = true;
    }
}