using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>Shortcuts for the test scenes: meters, unlocks, restart, and automatic respawn at the last checkpoint.</summary>
public class Phase2TestControls : MonoBehaviour
{
    const string Help =
        "A/D move   Shift sprint   Space jump (again mid-air: double jump)   S crouch\n" +
        "LMB/J saber   RMB/K block   E/F blaster   Q or 1/2 switch weapon   H/C heal\n" +
        "TEST KEYS   R restart scene   B saber boost   O force orb   M memory chip   X lose 25 HP   U lock/unlock blaster + double jump";

    [SerializeField] float respawnDelay = 2f;

    PlayerStats _player;
    float _respawnAt;
    bool _finaleDone, _hasBoss;

    void Start()
    {
        _player = FindFirstObjectByType<PlayerStats>();
        _player.Died += () => _respawnAt = Time.time + respawnDelay;
        var boss = FindFirstObjectByType<BossVader>();
        _hasBoss = boss != null;
        if (_hasBoss) boss.FinaleCompleted += () => _finaleDone = true;
    }

    void Update()
    {
        Keyboard k = Keyboard.current;
        if (k != null && k.rKey.wasPressedThisFrame)
        {
            Restart();
            return;
        }
        if (_player.IsDead)
        {
            if (Time.time >= _respawnAt) _player.GetComponent<PlayerRespawn>().ReviveAtCheckpoint();
            return;
        }
        if (k == null) return;
        GameManager game = GameManager.Instance;
        if (k.bKey.wasPressedThisFrame) _player.GetComponent<PlayerCombat>().ActivateSaberBoost();
        if (k.oKey.wasPressedThisFrame) { game.AddForceOrb(); _player.RestoreForce(25f); }
        if (k.mKey.wasPressedThisFrame) game.AddMemoryChip();
        if (k.xKey.wasPressedThisFrame) _player.TakeDamage(new DamageInfo { Amount = 25f, Unblockable = true });
        if (k.uKey.wasPressedThisFrame) game.SetUnlocks(!game.BlasterUnlocked, !game.DoubleJumpUnlocked);
    }

    static void Restart()
    {
#if UNITY_EDITOR
        // Test scenes aren't in Build Settings, so the normal loader can't find them.
        UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(
            SceneManager.GetActiveScene().path, new LoadSceneParameters(LoadSceneMode.Single));
#endif
    }

    void OnGUI()
    {
        GUI.skin.label.fontSize = Mathf.Max(11, Screen.height / 60);
        GUI.Label(new Rect(12, Screen.height * (_hasBoss ? 0.8f : 0.91f), Screen.width - 24, Screen.height / 11f), Help);
        if (!_finaleDone) return;
        GUI.skin.label.fontSize = Screen.height / 25;
        GUI.Label(new Rect(Screen.width * 0.25f, Screen.height * 0.2f, Screen.width * 0.5f, Screen.height * 0.2f),
            "Force Choke finished. Phase 4 fades to the epilogue here.\nPress R to restart.");
    }
}
