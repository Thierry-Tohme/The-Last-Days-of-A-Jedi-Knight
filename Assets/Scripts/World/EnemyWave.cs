using System.Collections;
using UnityEngine;

/// <summary>
/// An ambush. Each child object is one wave, and its enemies start switched off. Entering the trigger starts the
/// first wave; beating a wave starts the next; beating the last removes the barrier.
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class EnemyWave : MonoBehaviour
{
    [SerializeField] GameObject barrier;
    [SerializeField] float pauseBetweenWaves = 1f;
    [SerializeField] string startHint;

    public bool Started { get; private set; }
    public bool Cleared { get; private set; }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (Started || other.GetComponentInParent<PlayerStats>() == null) return;
        Started = true;
        if (!string.IsNullOrEmpty(startHint) && LevelFlow.Current != null) LevelFlow.Current.UI.ShowHint(startHint, 2.5f);
        StartCoroutine(Run());
    }

    IEnumerator Run()
    {
        for (int i = 0; i < transform.childCount; i++)
        {
            if (i > 0) yield return new WaitForSeconds(pauseBetweenWaves);
            EnemyBase[] wave = transform.GetChild(i).GetComponentsInChildren<EnemyBase>(true);
            foreach (EnemyBase e in wave) e.gameObject.SetActive(true);
            while (System.Array.Exists(wave, e => e != null && !e.IsDead)) yield return null;
        }
        Cleared = true;
        if (barrier == null) yield break;
        Sfx.Play(SoundId.DoorOpen);
        Destroy(barrier);
    }
}
