using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// A ship that flies in from the left and lands in a cloud of dust. It either drops Azur off at the start of a level
/// (run by LevelFlow) or comes to collect him at the end and flies off with him (run by LevelExit).
/// Landing and takeoff slow down to last as long as their sounds.
/// Place the ship where it should land; it hides itself when the level starts.
/// </summary>
public class ShipArrival : MonoBehaviour
{
    [SerializeField] GameObject dustVfx;
    [SerializeField] GameObject smokeVfx;

    [Header("Flight")]
    [Tooltip("Where the flight starts, relative to the landing spot.")]
    [SerializeField] Vector2 startOffset = new Vector2(-9.5f, 6f);
    [Tooltip("For extraction: stay hidden, then start just outside the left edge of the view instead.")]
    [SerializeField] bool fromScreenEdge;
    [Tooltip("Shortest landing flight. A longer ShipEngine sound stretches it.")]
    [SerializeField] float flightTime = 2.6f;
    [Tooltip("Degrees the nose is raised during the approach.")]
    [SerializeField] float noseUp = 8f;

    [Header("Landing")]
    [Tooltip("The engines stir up dust below this height.")]
    [SerializeField] float dustHeight = 2.5f;
    [SerializeField] float halfLength = 2.8f;
    [Tooltip("Where Azur drops out, relative to the landing spot.")]
    [SerializeField] Vector2 hatch = new Vector2(2.2f, 1.6f);

    const float SettleTime = 0.35f;

    public bool Landed { get; private set; }

    /// <summary>True once the landing animation is over.</summary>
    public bool Settled { get; private set; }

    Vector3 _spot;
    SpriteRenderer _azur;
    AudioSource _engine;

    void Awake()
    {
        _engine = gameObject.AddComponent<AudioSource>();
        _engine.playOnAwake = false;
        _spot = transform.position;
        if (fromScreenEdge) GetComponent<SpriteRenderer>().enabled = false;
        else Place(0f);
    }

    // Pausing the game pauses the engines too, so sound and motion stay together.
    void Update()
    {
        if (Time.timeScale == 0f) _engine.Pause();
        else _engine.UnPause();
    }

    /// <summary>Hides Azur until the ship has landed.</summary>
    public void Board(PlayerController player)
    {
        _azur = player.Visual.GetComponent<SpriteRenderer>();
        _azur.enabled = false;
    }

    /// <summary>Lands, then drops Azur off.</summary>
    public IEnumerator Arrive(PlayerController player, Func<bool> skip)
    {
        yield return Land(skip);
        yield return new WaitForSeconds(0.25f);

        player.Teleport((Vector2)_spot + hatch);
        _azur.enabled = true;
        yield return new WaitForFixedUpdate(); // the ground check needs a physics step to notice he has moved
        yield return new WaitForFixedUpdate();
        for (float t = 0f; t < 1.5f && !player.IsGrounded; t += Time.deltaTime) yield return null;
        yield return new WaitForSeconds(0.4f);
    }

    public IEnumerator Land(Func<bool> skip = null)
    {
        if (fromScreenEdge)
        {
            Camera view = Camera.main;
            startOffset.x = view.transform.position.x - view.orthographicSize * view.aspect - 3.5f - _spot.x;
            Place(0f);
            GetComponent<SpriteRenderer>().enabled = true;
        }

        float flight = Mathf.Max(flightTime, Sfx.PlayOn(SoundId.ShipEngine, _engine) - SettleTime);
        float nextDust = 0f;
        for (float t = 0f; t < flight && (skip == null || !skip()); t += Time.deltaTime)
        {
            Place(t / flight);
            if (transform.position.y - _spot.y < dustHeight && t >= nextDust)
            {
                nextDust = t + 0.12f;
                Puff(dustVfx, UnityEngine.Random.Range(-halfLength, halfLength), 1.5f);
            }
            yield return null;
        }
        Place(1f);
        Landed = true;

        Sfx.Play(SoundId.Land);
        GroundBlast();

        // The hull sinks onto its landing gear and springs back.
        for (float t = 0f; t < SettleTime; t += Time.deltaTime)
        {
            transform.localScale = new Vector3(1f, 1f - 0.08f * Mathf.Sin(t / SettleTime * Mathf.PI), 1f);
            yield return null;
        }
        transform.localScale = Vector3.one;
        Sfx.Play(SoundId.LandConfirm);
        Settled = true;
    }

    /// <summary>Lifts off and leaves past the right edge of the view as the sound ends.</summary>
    public IEnumerator TakeOff()
    {
        Vector3 from = transform.position;
        var hull = GetComponent<SpriteRenderer>();
        GroundBlast();
        float sound = Sfx.PlayOn(SoundId.ShipTakeoff, _engine);
        float natural = Mathf.Pow(Mathf.Max(0.1f, RightEdge() - hull.bounds.min.x) / 1.6f, 1f / 3f); // when the tail clears the view at full speed
        float duration = Mathf.Max(natural, sound);
        float speed = natural / duration;
        for (float t = 0f; t < duration || hull.bounds.min.x < RightEdge() && t < duration + 3f; t += Time.deltaTime)
        {
            float s = t * speed;
            transform.position = from + new Vector3(s * s * s * 1.6f, s * 1.3f, 0f);
            yield return null;
        }
        gameObject.SetActive(false);
    }

    /// <summary>Just outside the right edge of the view.</summary>
    static float RightEdge()
    {
        Camera view = Camera.main;
        return view.transform.position.x + view.orthographicSize * view.aspect + 0.2f;
    }

    /// <summary>0 = start of the flight, 1 = landed. Fast approach, then a gentle descent.</summary>
    void Place(float progress)
    {
        float across = Mathf.Pow(1f - Mathf.Clamp01(progress / 0.8f), 3f);
        float up = 1f - Mathf.SmoothStep(0f, 1f, progress);
        transform.position = _spot + new Vector3(startOffset.x * across, startOffset.y * up, 0f);
        transform.rotation = Quaternion.Euler(0f, 0f, noseUp * up);
    }

    /// <summary>The cloud of dust and smoke at touchdown and liftoff.</summary>
    void GroundBlast()
    {
        for (int i = -2; i <= 2; i++) Puff(dustVfx, i * halfLength * 0.5f, 2.5f);
        Puff(smokeVfx, -halfLength, 1.3f);
        Puff(smokeVfx, halfLength, 1.3f);
    }

    void Puff(GameObject prefab, float x, float scale)
    {
        GameObject puff = Instantiate(prefab, _spot + new Vector3(x, 0.1f, 0f), Quaternion.identity);
        puff.transform.localScale = Vector3.one * scale;
    }
}
