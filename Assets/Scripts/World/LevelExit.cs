using System.Collections;
using UnityEngine;

/// <summary>
/// Ends the level when the objective is done. With a ship, it first lands once the objective is done and the pad is in
/// view, then flies away with Azur aboard.
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class LevelExit : MonoBehaviour
{
    [Tooltip("Shown only while the exit can be used.")]
    [SerializeField] GameObject marker;
    [Tooltip("Seconds between finishing the objective and the exit opening, so the area-cleared sound is heard first.")]
    [SerializeField] float openDelay;
    [Tooltip("Optional. Takes off before the next level loads.")]
    [SerializeField] Transform ship;
    [Tooltip("Optional. The ship waits until this ambush is beaten.")]
    [SerializeField] EnemyWave requiredWave;
    [SerializeField] string inboundHint = "EXTRACTION SHIP INBOUND";
    [SerializeField] string lockedHint = "OBJECTIVE NOT COMPLETE";

    public ShipArrival Arrival { get; private set; }
    public bool ShipCalled { get; private set; }

    float _nextHint, _doneFor;

    void Awake()
    {
        if (ship != null) Arrival = ship.GetComponent<ShipArrival>();
    }

    bool ShipReady => Arrival == null || Arrival.Settled;

    void Update()
    {
        LevelFlow flow = LevelFlow.Current;
        if (flow == null) return;
        if (Arrival != null && !ShipCalled && ObjectiveDone(flow) && PadInView())
        {
            ShipCalled = true;
            flow.UI.ShowHint(inboundHint, 3f);
            StartCoroutine(Arrival.Land());
        }
        _doneFor = ObjectiveDone(flow) ? _doneFor + Time.deltaTime : 0f;
        if (marker != null) marker.SetActive(!flow.IsComplete && IsOpen(flow));
    }

    bool ObjectiveDone(LevelFlow flow) => flow.IsPlaying && flow.CanExit && (requiredWave == null || requiredWave.Cleared);

    bool IsOpen(LevelFlow flow) => ObjectiveDone(flow) && ShipReady && _doneFor >= openDelay;

    bool PadInView()
    {
        Camera view = Camera.main;
        return Mathf.Abs(ship.position.x - view.transform.position.x) < view.orthographicSize * view.aspect - 1f;
    }

    void OnTriggerStay2D(Collider2D other)
    {
        LevelFlow flow = LevelFlow.Current;
        if (flow == null || !flow.IsPlaying || flow.IsComplete || other.GetComponentInParent<PlayerStats>() == null) return;
        if (ObjectiveDone(flow))
        {
            if (IsOpen(flow)) flow.Complete(this);
        }
        else if (Time.time >= _nextHint)
        {
            _nextHint = Time.time + 4f;
            flow.UI.ShowHint(lockedHint, 2.5f);
        }
    }

    public IEnumerator Depart(PlayerController player)
    {
        if (Arrival == null) yield break;
        player.Visual.GetComponent<SpriteRenderer>().enabled = false; // aboard
        yield return Arrival.TakeOff();
        yield return new WaitForSeconds(0.3f);
    }
}
