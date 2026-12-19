using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Persistent run state: ability unlocks and pickup counters. Creates itself on first use, so any scene
/// can be played directly without a setup object.
/// </summary>
public class GameManager : MonoBehaviour
{
    static GameManager _instance;

    public static GameManager Instance
    {
        get
        {
            if (_instance == null && Application.isPlaying)
            {
                _instance = new GameObject("GameManager").AddComponent<GameManager>();
                DontDestroyOnLoad(_instance.gameObject);
            }
            return _instance;
        }
    }

    /// <summary>Check before using Instance in OnDestroy, so shutting down doesn't create a new one.</summary>
    public static bool Exists => _instance != null;

    public bool BlasterUnlocked { get; private set; }
    public bool DoubleJumpUnlocked { get; private set; }
    public int MemoryChips { get; private set; }
    public int MemoryChipsRequired { get; private set; }
    public int ForceOrbs { get; private set; }
    public bool HasAllChips => MemoryChips >= MemoryChipsRequired;
    public int EnemiesRemaining => _enemies.Count;
    public int EnemiesDefeated { get; private set; }

    /// <summary>Raised when the last enemy present is defeated. Can happen again if an ambush brings in more.</summary>
    public event Action AllEnemiesCleared;

    readonly HashSet<EnemyBase> _enemies = new HashSet<EnemyBase>();

    // Statics survive between plays when domain reload is disabled in Project Settings.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => _instance = null;

    /// <summary>Called by each level on load. Sets that level's unlocks and clears its counters.</summary>
    public void BeginLevel(bool blaster, bool doubleJump, int chipsRequired)
    {
        SetUnlocks(blaster, doubleJump);
        MemoryChipsRequired = chipsRequired;
        MemoryChips = 0;
        ForceOrbs = 0;
        _enemies.Clear();
        EnemiesDefeated = 0;
        AllEnemiesCleared = null; // listeners belong to the previous scene
    }

    public void RegisterEnemy(EnemyBase enemy) => _enemies.Add(enemy);

    /// <summary>For enemies removed without being beaten, such as when their scene unloads.</summary>
    public void ForgetEnemy(EnemyBase enemy) => _enemies.Remove(enemy);

    public void EnemyDefeated(EnemyBase enemy)
    {
        if (!_enemies.Remove(enemy)) return;
        EnemiesDefeated++;
        if (_enemies.Count == 0) AllEnemiesCleared?.Invoke();
    }

    public void SetUnlocks(bool blaster, bool doubleJump)
    {
        BlasterUnlocked = blaster;
        DoubleJumpUnlocked = doubleJump;
    }

    public void AddMemoryChip() => MemoryChips++;
    public void AddForceOrb() => ForceOrbs++;
}
