using System;
using UnityEngine;

// Add new sounds at the end: the library asset stores these by number.
public enum SoundId
{
    Jump, DoubleJump, Land, SaberSwing, SaberHit, SaberClash, BoltDeflect, BoltImpact, PlayerShoot, PlayerHurt, PlayerDeath,
    HealStart, PitFall, PickupOrb, PickupChip, PickupBoost, Checkpoint,
    EnemySwing, EnemyShoot, EnemyHurt, DroidDeath, CloneDeath,
    BossSwing, BossForcePush, BossSaberThrow, ForceChoke,
    DoorOpen, DoorLocked, LevelComplete,
    UIButtonClick, DialogueBlip, LowHealthHeartbeat, ShipEngine, AzurEntrance, VaderEntrance,
    ShipTakeoff, LandConfirm, VaderEntranceChoir, AreaCleared
}

/// <summary>Maps each game event to audio clips. Events with no clips are silent.</summary>
[CreateAssetMenu(menuName = "Jedi/Sound Library")]
public class SoundLibrary : ScriptableObject
{
    [Serializable]
    public class Entry
    {
        [HideInInspector] public string name;
        public SoundId id;
        [Tooltip("One is picked at random each time.")]
        public AudioClip[] clips;
        [Range(0f, 1f)] public float volume = 0.8f;
        [Tooltip("A pitch between these two is picked each time. 1 is the recorded pitch.")]
        [Range(0.5f, 1.5f)] public float minPitch = 0.94f;
        [Range(0.5f, 1.5f)] public float maxPitch = 1.06f;
    }

    public Entry[] entries = new Entry[0];

    /// <summary>Adds a slot for any event that lacks one, keeping clips already assigned.</summary>
    public void AddMissingEntries()
    {
        foreach (SoundId id in Enum.GetValues(typeof(SoundId)))
        {
            if (Array.Exists(entries, e => e.id == id)) continue;
            Array.Resize(ref entries, entries.Length + 1);
            entries[entries.Length - 1] = new Entry { id = id, name = id.ToString(), clips = new AudioClip[0] };
        }
    }
}
