using System.Collections;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using static PlayTestRunner;

/// <summary>Automated checks for enemies, drops, hazards and checkpoints (Phase3_Enemies) and Vader (Phase3_Boss).</summary>
public static class Phase3PlayTest
{
    [MenuItem("Tools/Jedi/Phase 3/Run Play Test", true)]
    static bool CanRun() => EditorApplication.isPlaying &&
        (Object.FindFirstObjectByType<EnemyBase>() != null || Object.FindFirstObjectByType<BossVader>() != null);

    [MenuItem("Tools/Jedi/Phase 3/Run Play Test")]
    static void Run()
    {
        if (Object.FindFirstObjectByType<BossVader>() != null) Begin("Phase3Boss", BossScript());
        else Begin("Phase3Enemies", EnemyScript());
    }

    static EnemyBase Find(string name) =>
        Object.FindObjectsByType<EnemyBase>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(e => e.name == name);

    /// <summary>Wakes one enemy for its turn; the rest stay switched off so fights can't overlap.</summary>
    static EnemyBase Wake(string name)
    {
        EnemyBase e = Find(name);
        e.gameObject.SetActive(true);
        return e;
    }

    static Pickup[] Chips() => Object.FindObjectsByType<Pickup>(FindObjectsSortMode.None).Where(p => p.name.StartsWith("MemoryChip")).ToArray();

    static IEnumerator EnemyScript()
    {
        GameManager game = GameManager.Instance;
        int clearedEvents = 0;
        game.AllEnemiesCleared += () => clearedEvents++;
        Keys(); yield return 0.3f;
        Check(game.EnemiesRemaining == 6, "6 enemies registered, got " + game.EnemiesRemaining);

        foreach (EnemyBase e in Object.FindObjectsByType<EnemyBase>(FindObjectsSortMode.None)) e.gameObject.SetActive(false);

        // Placed pickups
        Stats.DrainForce(50f); float force = Stats.Force;
        Teleport(6f); yield return 0.2f;
        Check(Stats.Force > force + 20f && game.ForceOrbs == 1, "force orb, force " + force + " to " + Stats.Force);
        Teleport(8f); yield return 0.2f;
        Check(Combat.BoostRemaining > 11f, "saber boost pickup, " + Combat.BoostRemaining + "s");
        yield return 12.2f; // let it run out so damage numbers are plain
        Check(Combat.BoostRemaining <= 0f, "boost expires");

        // Melee droid: chases, hurts, is blocked, dies for good, drops a chip
        EnemyBase melee = Wake("DroidMk1Melee");
        Refill(); Teleport(melee.transform.position.x - 6f); float startGap = 6f; yield return 1.2f;
        Check(melee.IsAlerted && Mathf.Abs(melee.transform.position.x - Player.transform.position.x) < startGap - 1f, "melee droid chases");
        yield return 2.5f;
        Check(Stats.Health < 100f, "melee droid hurts, health " + Stats.Health);
        Teleport(melee.transform.position.x - 1.1f); Keys(Key.K); Refill(); yield return 0.8f;
        Stats.RestoreHealth(100f); yield return 2.5f;
        Check(Mathf.Approximately(Stats.Health, 100f) && Seen.Contains("Deflect"), "melee droid strike blocked, health " + Stats.Health);
        Keys(); yield return 0.1f;
        for (int i = 0; i < 12 && !melee.IsDead; i++)
        {
            if (Mathf.Abs(melee.transform.position.x - Player.transform.position.x) > 1.3f)
                Teleport(melee.transform.position.x - 1f);
            Keys(Key.J); yield return 0.1f;
            Keys(); yield return 0.15f;
        }
        Check(melee.IsDead && game.EnemiesRemaining == 5 && game.EnemiesDefeated == 1, "saber kills it, remaining " + game.EnemiesRemaining);
        yield return 0.6f;
        Pickup chip = Chips().FirstOrDefault();
        if (chip != null) Teleport(chip.transform.position.x);
        yield return 0.3f;
        Check(game.MemoryChips == 1, "chip dropped and collected, chips " + game.MemoryChips);
        yield return 5f;
        Check(melee == null && Find("DroidMk1Melee") == null && game.EnemiesRemaining == 5, "stays dead: body gone, remaining " + game.EnemiesRemaining);

        // Ranged droid: shoots, deflected bolts hurt it
        EnemyBase ranged = Wake("DroidMk1Ranged");
        Refill(); Teleport(ranged.transform.position.x - 6f); yield return 3f;
        Check(Stats.Health < 100f, "ranged droid hurts, health " + Stats.Health);
        Teleport(ranged.transform.position.x - 6f); Keys(Key.K); Refill(); yield return 0.8f;
        Stats.RestoreHealth(100f); Stats.RestoreForce(100f); yield return 4.5f;
        Check(Mathf.Approximately(Stats.Health, 100f) && (ranged == null || ranged.Health < 45f), "bolts deflected back at droid");
        Keys(); yield return 0.2f;

        EnemyBase mk2Ranged = Wake("DroidMk2Ranged");
        Teleport(mk2Ranged.transform.position.x - 1.5f); yield return 2.5f;
        Check(Mathf.Abs(mk2Ranged.transform.position.x - Player.transform.position.x) > 2f, "ranged droid backs away to keep its distance");
        mk2Ranged.gameObject.SetActive(false);
        if (ranged != null) ranged.gameObject.SetActive(false);

        // Checkpoint and pit
        Refill(); Teleport(29f); yield return 0.3f;
        Check(Object.FindObjectsByType<Checkpoint>(FindObjectsSortMode.None).Any(c => c.IsActive), "checkpoint lights up");
        yield return 0.7f; Refill();
        Teleport(25.5f); yield return 1.6f;
        Check(Mathf.Approximately(Stats.Health, 85f) && Mathf.Abs(Player.transform.position.x - 29f) < 0.5f && Player.IsGrounded,
            "pit costs 15 and returns to checkpoint, health " + Stats.Health + ", x " + Player.transform.position.x);

        // Spikes
        yield return 1.6f; Refill(); Teleport(36f); yield return 0.3f;
        Check(Mathf.Approximately(Stats.Health, 85f), "spikes hurt, health " + Stats.Health);
        Teleport(30f); yield return 0.8f;

        // Enemy lost down a pit still counts, and its chip lands on solid ground
        EnemyBase mk2 = Wake("DroidMk2Melee");
        int before = game.EnemiesRemaining;
        yield return 0.3f;
        mk2.transform.position = new Vector3(61.5f, 1.5f, 0f); yield return 2f;
        chip = Chips().OrderByDescending(p => p.transform.position.x).FirstOrDefault();
        Check(game.EnemiesRemaining == before - 1 && chip != null && chip.transform.position.y > 2.3f && chip.transform.position.x < 60f,
            "pit kill counts, chip at " + (chip != null ? chip.transform.position.ToString() : "none"));

        // Clones hit harder and don't stun-lock
        EnemyBase clone = Wake("CloneMelee");
        Refill(); Teleport(clone.transform.position.x - 5f); yield return 2f;
        Check(Stats.Health <= 82f, "clone hits for 18+, health " + Stats.Health);
        clone.TakeDamage(Hit(1f)); yield return 0.3f;
        float vx = 0f;
        clone.TakeDamage(Hit(1f)); vx = clone.GetComponent<Rigidbody2D>().linearVelocity.x;
        Check(Mathf.Abs(vx) < 4.5f && !clone.IsDead, "clone shrugs off follow-up stagger");

        // Clear the rest: the event fires exactly once
        foreach (EnemyBase e in Object.FindObjectsByType<EnemyBase>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            e.gameObject.SetActive(true);
            if (!e.IsDead) e.TakeDamage(Hit(999f));
        }
        yield return 0.3f;
        Check(game.EnemiesRemaining == 0 && game.EnemiesDefeated == 6 && clearedEvents == 1, "area clear, events " + clearedEvents);

        // Player death and retry must not bring anyone back
        Teleport(40f); Stats.LoseHealth(500f); yield return 3f;
        Check(!Stats.IsDead && Mathf.Abs(Player.transform.position.x - 29f) < 0.5f, "retry from checkpoint, x " + Player.transform.position.x);
        yield return 3f;
        Check(Object.FindFirstObjectByType<EnemyBase>() == null && game.EnemiesRemaining == 0, "no enemy returned after the retry");
    }

    static IEnumerator BossScript()
    {
        var boss = Object.FindFirstObjectByType<BossVader>();
        bool completed = false;
        boss.FinaleCompleted += () => completed = true;
        var so = new SerializedObject(boss);
        so.FindProperty("survivalTime").floatValue = 45f; // shorter than the real fight
        so.ApplyModifiedPropertiesWithoutUndo();
        Watched = boss.GetComponentInChildren<Animator>();
        SeenOnWatched.Clear();

        Keys(); yield return 0.3f;
        Check(!boss.FightStarted, "waits for the player");
        Teleport(12f); yield return 0.5f;
        Check(boss.FightStarted, "fight starts");

        bool sawThrow = false;
        float lowest = 1f, hurtMost = 100f, pushed = 0f;
        for (int i = 0; i < 600 && !boss.FinaleStarted; i++)
        {
            bool near = i / 40 % 2 == 0;
            if (i % 40 == 0)
            {
                float x = boss.transform.position.x, gap = near ? 1.6f : 7f;
                bool left = x - gap > 1f;
                Teleport(left ? x - gap : x + gap, left ? 1 : -1);
            }
            if (near && i % 5 == 0) Keys(Key.J); else Keys();
            if (Object.FindFirstObjectByType<ThrownSaber>() != null) sawThrow = true;
            lowest = Mathf.Min(lowest, boss.Health01);
            hurtMost = Mathf.Min(hurtMost, Stats.Health);
            pushed = Mathf.Max(pushed, Mathf.Abs(Body.linearVelocity.x));
            if (Stats.Health < 60f) Stats.RestoreHealth(100f);
            yield return 0.1f;
        }
        Keys();
        foreach (string s in new[] { "Taunt", "Walk", "Attack", "ForcePush", "Block" }) Check(SeenOnWatched.Contains(s), "Vader uses " + s);
        Check(sawThrow, "Vader throws his saber");
        Check(hurtMost < 100f && pushed > 12f, "Vader hurts (lowest " + hurtMost + ") and push launches player at " + pushed);
        Check(lowest < 1f && lowest >= 0.4f, "his bar dents but never empties, lowest " + lowest);
        Check(boss.FinaleStarted && boss.FightTime >= 44.9f, "survival timer starts the finale at " + boss.FightTime + "s");

        float waited = 0f;
        while (!completed && waited < 14f) { waited += 0.25f; yield return 0.25f; }
        Check(completed && SeenOnWatched.Contains("Choke") && Seen.Contains("Choked"), "Force Choke plays, " + waited + "s");
        Check(Player.transform.position.y > 2.5f && Stats.Health <= 1.1f && !Stats.IsDead, "player lifted, health " + Stats.Health + ", not a Game Over");
        Check(boss.Health01 > 0.99f, "boss bar is full again");

        // Second run: low health does not trigger it, and does not end the game
        EditorSceneManager.LoadSceneInPlayMode(SceneManager.GetActiveScene().path, new LoadSceneParameters(LoadSceneMode.Single));
        yield return 1.5f;
        boss = Object.FindFirstObjectByType<BossVader>();
        Teleport(12f); yield return 0.5f;
        Stats.TakeDamage(Hit(500f)); yield return 2f;
        Check(!boss.FinaleStarted && !Stats.IsDead && Stats.Health >= 1f && Stats.Health < 2f, "a lethal hit leaves 1 health and the fight goes on, health " + Stats.Health);
    }
}
