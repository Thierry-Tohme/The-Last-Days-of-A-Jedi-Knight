using System.Collections;
using UnityEngine;

/// <summary>
/// Vader's entrance. He is absent until Azur reaches the arena; then the hall darkens, red energy and smoke gather, he
/// forms as a black silhouette, and the fight starts. Turn off "Start When Player Near" on BossVader when using this.
/// </summary>
[RequireComponent(typeof(BossVader))]
public class BossEntrance : Entrance
{
    [SerializeField] GameObject smokeVfx;
    [SerializeField] SpriteRenderer vader;
    [Tooltip("Second sound, played on top of the one above. Both hit at 3 seconds.")]
    [SerializeField] EntranceSfx choir;

    [Header("Timing")]
    [SerializeField] float triggerRange = 10f;
    [SerializeField] float gatherTime = 1.6f;
    [SerializeField] float formTime = 0.9f;
    [SerializeField] float stareTime = 0.6f;
    [Tooltip("How far the camera looks towards him.")]
    [SerializeField] float cameraLook = 4f;

    public bool Started { get; private set; }
    public bool IsVisible => vader.enabled;

    Rigidbody2D _body;
    PlayerController _player;

    protected override void Awake()
    {
        base.Awake();
        _body = GetComponent<Rigidbody2D>();
        _body.simulated = false; // nothing can touch or shoot him yet
        vader.enabled = false;
    }

    // If the entrance is ever cut short, nothing keeps sounding or stays turned down.
    void OnDisable()
    {
        FadeOutSound(0.3f);
        if (choir != null) choir.FadeOut(0.3f);
        if (MusicManager.DuckedBy == this) MusicManager.DuckedBy = null;
    }

    void Start() => _player = FindFirstObjectByType<PlayerController>();

    void Update()
    {
        LevelFlow flow = LevelFlow.Current;
        if (Started || flow == null || !flow.IsPlaying) return;
        if (Mathf.Abs(_player.transform.position.x - transform.position.x) > triggerRange) return;
        Started = true;
        StartCoroutine(Play());
    }

    IEnumerator Play()
    {
        MusicManager.DuckedBy = this;
        PlaySound(SoundId.VaderEntrance);
        if (choir != null) choir.Play(SoundId.VaderEntranceChoir);
        Vector2 feet = transform.position;
        _player.ControlLocked = true;
        _player.GetComponent<PlayerCombat>().Interrupt();
        _player.Face(feet.x - _player.transform.position.x);
        StartCoroutine(Look(cameraLook, 0.8f));
        yield return FadeLight(dimmed, 0.5f);

        yield return Gather(feet, gatherTime, false);
        vader.enabled = true;
        _body.simulated = true;
        yield return Gather(feet, formTime, true);

        Impact(feet, 3.5f, 0.5f);
        for (float t = 0f; t < 0.3f; t += Time.deltaTime)
        {
            vader.color = Color.Lerp(Color.black, Color.white, t / 0.3f);
            yield return null;
        }
        vader.color = Color.white;
        yield return new WaitForSeconds(stareTime);
        MusicManager.DuckedBy = null;

        StartCoroutine(Look(0f, 0.8f));
        _player.ControlLocked = false;
        GetComponent<BossVader>().StartFight();
    }

    /// <summary>Red energy streams in and smoke rises, optionally while his silhouette fades in.</summary>
    IEnumerator Gather(Vector2 feet, float seconds, bool forming)
    {
        float next = 0f;
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            if (t >= next)
            {
                next += 0.14f;
                Fx(gatherVfx, feet + Vector2.up * 1.2f, 1.2f);
                Fx(smokeVfx, feet + new Vector2(Random.Range(-0.7f, 0.7f), Random.Range(0.1f, 1.4f)));
                View.Shake(forming ? 0.1f : 0.05f, 0.3f);
            }
            if (forming) vader.color = new Color(0f, 0f, 0f, t / seconds);
            yield return null;
        }
    }

    IEnumerator Look(float to, float seconds)
    {
        float from = View.CutsceneLook;
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            View.CutsceneLook = Mathf.SmoothStep(from, to, t / seconds);
            yield return null;
        }
        View.CutsceneLook = to;
    }
}