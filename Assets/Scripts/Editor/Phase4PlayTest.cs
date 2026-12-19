using System;
using System.Collections;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using static PlayTestRunner;
using Object = UnityEngine.Object;

/// <summary>
/// Plays the whole game from the main menu to the ending. Enemies are defeated by script, but Azur crosses every
/// level on the virtual keyboard, which proves the terrain can be completed.
/// </summary>
public static class Phase4PlayTest
{
    [MenuItem("Tools/Jedi/Phase 4/Run Play Test (from MainMenu)", true)]
    static bool CanRun() => EditorApplication.isPlaying && SceneManager.GetActiveScene().name == SceneFlow.MainMenu;

    [MenuItem("Tools/Jedi/Phase 4/Run Play Test (from MainMenu)")]
    static void Run()
    {
        Begin("Phase4", Script());
        NoPlayer = true;
    }

    static string Scene => SceneManager.GetActiveScene().name;
    static LevelFlow Flow => LevelFlow.Current;
    static GameManager Game => GameManager.Instance;
    static EnemyBase[] Enemies() => Object.FindObjectsByType<EnemyBase>(FindObjectsSortMode.None).Where(e => !e.IsDead).ToArray();

    /// <summary>Runs a nested script inside the current one.</summary>
    static IEnumerator Flatten(IEnumerator outer)
    {
        while (outer.MoveNext())
        {
            if (outer.Current is IEnumerator inner)
            {
                IEnumerator flat = Flatten(inner);
                while (flat.MoveNext()) yield return flat.Current;
            }
            else yield return outer.Current;
        }
    }

    static IEnumerator Script()
    {
        int savedProgress = PlayerPrefs.GetInt(SceneFlow.ProgressKey, 0);
        IEnumerator all = Flatten(Game4());
        while (true)
        {
            bool more;
            try { more = all.MoveNext(); }
            catch { SceneFlow.HighestLevel = savedProgress; throw; }
            if (!more) break;
            yield return all.Current;
        }
        SceneFlow.HighestLevel = savedProgress;
    }

    static IEnumerator Game4()
    {
        Keys(); yield return 0.5f;
        var menu = Object.FindFirstObjectByType<MainMenu>();
        var azur = GameObject.Find("Azur").GetComponent<SpriteRenderer>();
        bool idle = true;
        for (int i = 0; i < 30; i++)
        {
            idle &= azur.sprite.name.StartsWith("player_azur_vox_idle_0");
            yield return 0.05f;
        }
        Check(idle, "menu character stays in idle");
        SceneFlow.HighestLevel = 0;
        menu.NewGameButton.onClick.Invoke();
        yield return Enter(0);
        Check(!Game.BlasterUnlocked && !Game.DoubleJumpUnlocked && Game.MemoryChipsRequired == 6 && Game.EnemiesRemaining == 9,
            "Level 1: saber only, 6 chips, enemies " + Game.EnemiesRemaining);

        int figures = Object.FindObjectsByType<Animator>(FindObjectsSortMode.None).Count(a =>
            a.GetComponentInParent<PlayerStats>() == null && a.GetComponentInParent<EnemyBase>() == null &&
            a.GetComponent<SpriteRenderer>().sortingLayerName == GameLayers.Sorting.Props && a.GetComponent<Checkpoint>() == null);
        Check(figures == 0, "no stray characters in Level 1, found " + figures);

        yield return LowHealthScreen();

        // Pause
        Keys(Key.Escape); yield return 0f; Keys();
        for (int i = 0; i < 20; i++) yield return 0f;
        Check(Flow.IsPaused && Time.timeScale == 0f && Flow.UI.IsPauseShown, "Escape pauses");
        Flow.UI.ResumeButton.onClick.Invoke(); yield return 0.1f;
        Check(!Flow.IsPaused && Time.timeScale == 1f && !Flow.UI.IsPauseShown, "Resume");

        // Exit locked
        Teleport(118.5f); yield return 0.3f;
        Check(!Flow.IsComplete && Flow.UI.Hint.Contains("NOT COMPLETE"), "exit refuses while droids remain");
        yield return 1f;
        Check(!ShipVisible && !ExitPoint.ShipCalled, "no extraction ship while droids remain");

        // Game Over and retry
        Teleport(70.5f); yield return 0.3f;
        Stats.LoseHealth(500f); yield return 1.6f;
        Check(Flow.UI.IsGameOverShown, "Game Over appears");
        int before = Game.EnemiesRemaining;
        Flow.UI.RetryButton.onClick.Invoke(); yield return 0.2f;
        Check(!Stats.IsDead && !Flow.UI.IsGameOverShown && Mathf.Abs(Player.transform.position.x - 70.5f) < 1f && Game.EnemiesRemaining == before, "Retry returns to the checkpoint");

        yield return KillAndCollect();
        Check(Game.EnemiesRemaining == 0 && Game.MemoryChips == 9, "all droids down, chips " + Game.MemoryChips);
        Teleport(8f); yield return 0.2f;
        Check(!ExitPoint.ShipCalled, "ship waits until the landing pad is in view");
        yield return Travel(118f, 45f);
        yield return AwaitShip();
        Check(Flow.IsComplete, "Level 1 crossed on foot and completed, x " + X);
        yield return LeaveTo(1);

        // Level 2
        yield return Enter(1);
        Check(Game.BlasterUnlocked && !Game.DoubleJumpUnlocked && Game.EnemiesRemaining == 14, "Level 2: blaster unlocked, enemies " + Game.EnemiesRemaining);
        var gate = Object.FindFirstObjectByType<BaseDoor>();
        Teleport(99.2f); yield return 0.4f;
        Check(!gate.IsOpen && Flow.UI.Hint.Contains("GATE LOCKED"), "gate locked without chips");
        Keys(Key.D); yield return 1f; Keys();
        Check(X < 101f, "gate blocks the way, x " + X);
        foreach (EnemyBase e in Enemies().Where(e => e.transform.position.x < 101f)) e.TakeDamage(Hit(999f));
        yield return 0.8f;
        yield return Collect();
        Check(Game.MemoryChips == 9 && !Flow.CanExit, "perimeter chips " + Game.MemoryChips);
        Check(Flow.Objective().Contains("Open the base gate"), "objective: " + Flow.Objective());
        Teleport(4f); yield return 0.2f;
        yield return Travel(107f, 45f);
        Check(gate.IsOpen && X > 104f, "perimeter crossed on foot, gate opens, x " + X);
        Teleport(141f); yield return 0.3f;
        Check(!Flow.IsComplete && Flow.Objective().Contains("Clear the command room"), "console waits for the room");
        Teleport(107f); yield return 0.1f;
        yield return KillAndCollect();
        Teleport(107f); yield return 0.2f;
        for (int i = 0; i < 30 && !Sounding("PortalIntro"); i++) yield return 0.1f; // it opens a moment after the room is clear
        Check(Sounding("PortalIntro"), "portal sound starts when the portal opens");
        yield return Travel(140.5f, 20f);
        Check(Flow.IsComplete, "Level 2 complete, x " + X);
        yield return LeaveTo(2);

        // Level 3
        yield return Enter(2);
        Check(Game.BlasterUnlocked && Game.DoubleJumpUnlocked && Game.EnemiesRemaining == 2, "Level 3: double jump unlocked, loose clones " + Game.EnemiesRemaining);
        Teleport(8.2f); Keys(Key.D); yield return 0.4f; Keys(); yield return 0.2f;
        Check(Game.EnemiesRemaining == 4 && Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Count(g => g.name == "EnergyBarrier") == 4, "ambush starts behind a barrier");
        Game.SetUnlocks(true, false);
        yield return ClearWaves("Ambush_Betrayal");
        Teleport(12f); yield return 0.2f;
        yield return Travel(39f, 6f, true);
        Check(X < 37f, "first gap can't be crossed without double jump, x " + X);
        Game.SetUnlocks(true, true);
        Refill(); Teleport(12f); yield return 0.3f;
        foreach ((string name, float from, float to) in new[] { ("Ambush_Ruins", 12f, 44f), ("Ambush_Ridge", 44f, 129f), ("Ambush_Starfighter", 129f, 174f) })
        {
            yield return Travel(to, 45f);
            if (name == "Ambush_Starfighter") Check(!ExitPoint.ShipCalled && !ShipVisible, "no starfighter before the last ambush");
            Check(X >= to - 1f, "Level 3 crossed on foot from " + from + " to " + to + ", x " + X);
            yield return ClearWaves(name);
        }
        yield return Travel(185f, 15f);
        yield return AwaitShip();
        Check(Flow.IsComplete, "Level 3 complete, x " + X);
        yield return LeaveTo(3);

        // Level 4 and the ending
        yield return Enter(3);
        var boss = Object.FindFirstObjectByType<BossVader>();
        Check(Game.BlasterUnlocked && Game.DoubleJumpUnlocked && !boss.FightStarted, "Level 4: all abilities, Vader waits");
        Check(SceneFlow.HighestLevel == 3, "progress saved for Continue");
        var entrance = boss.GetComponent<BossEntrance>();
        Check(!entrance.IsVisible && !entrance.Started, "Vader is absent at first");
        Check(Sounding("Music_VaderBoss"), "boss music is already playing before Vader appears");
        yield return Travel(26.5f, 5f);
        Keys(Key.D); yield return 0.5f; Keys();
        float stopped = X;
        Check(entrance.Started && !boss.FightStarted && Player.ControlLocked, "his entrance starts as Azur reaches the arena, x " + X);
        Check(Sounding("VaderEntrance") && Sounding("VaderEntranceChoir") && MusicManager.DuckedBy != null, "both entrance sounds play together, boss music turned down");
        for (int i = 0; i < 60 && !boss.FightStarted; i++) yield return 0.1f;
        Check(boss.FightStarted && entrance.IsVisible && !Player.ControlLocked && Mathf.Abs(X - stopped) < 0.5f, "fight starts after the entrance and control returns");
        yield return 1f;
        Check(Mathf.Abs(Object.FindFirstObjectByType<UnityEngine.Rendering.Universal.Light2D>().intensity - 1f) < 0.01f && Object.FindFirstObjectByType<CameraFollow2D>().CutsceneLook == 0f, "light and camera back to normal");
        Check(Sounding("Music_VaderBoss"), "boss music plays during the fight");
        Stats.TakeDamage(Hit(500f));
        yield return 1f;
        Check(!boss.FinaleStarted && !Stats.IsDead && Stats.Health == 1f && !Flow.UI.IsGameOverShown, "a lethal hit leaves 1 health: no Game Over and no early choke");
        float lowest = 100f, chokedAt = -1f;
        bool gameOver = false;
        for (int i = 0; i < 500 && Scene != SceneFlow.Ending; i++)
        {
            if (boss != null)
            {
                lowest = Mathf.Min(lowest, Stats.Health);
                gameOver |= Flow.UI.IsGameOverShown;
                if (chokedAt < 0f && boss.FinaleStarted) chokedAt = boss.FightTime;
            }
            yield return 0.2f;
        }
        Check(Mathf.Abs(chokedAt - 72f) < 0.5f, "the choke starts after " + chokedAt + " s of fighting");
        Check(Scene == SceneFlow.Ending, "Force Choke fades to the ending");
        Check(lowest == 0f && !gameOver, "the choke drains health to " + lowest + " without a Game Over");
        yield return 2.5f;
        Check(Object.FindFirstObjectByType<EndingScreen>().Page == 0, "epilogue text shows");
        for (int i = 0; i < 200 && Scene != SceneFlow.MainMenu; i++) yield return 0.25f;
        Check(Scene == SceneFlow.MainMenu, "returns to the main menu");
        yield return 0.5f;
        Check(Object.FindFirstObjectByType<MainMenu>().ContinueButton.interactable, "Continue is available");
    }

    static float X => Player.transform.position.x;

    /// <summary>Waits for a level to load and skips its intro with the keyboard.</summary>
    static IEnumerator Enter(int level)
    {
        for (int i = 0; i < 60 && Scene != SceneFlow.Levels[level]; i++) yield return 0.1f;
        Check(Scene == SceneFlow.Levels[level], "loaded " + Scene);
        yield return 0.3f;
        if (level == 0) yield return WatchArrival();
        if (level == 3) yield return WatchEntrance();
        for (int i = 0; i < 80 && !Flow.IsPlaying; i++)
        {
            Keys(Key.Enter); yield return 0.08f;
            Keys(); yield return 0.08f;
        }
        Check(Flow.IsPlaying && !Player.ControlLocked, "intro ends and control returns");
        yield return 0.2f;
        CheckCheckpointsClear();
    }

    static void CheckCheckpointsClear()
    {
        var others = Object.FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None).Where(r => r.sprite != null &&
            (r.transform.parent != null && r.transform.parent.name == "Props" || r.GetComponentInParent<Pickup>() != null)).ToArray();
        var cps = Object.FindObjectsByType<Checkpoint>(FindObjectsSortMode.None);
        string bad = "";
        foreach (Checkpoint c in cps)
        {
            Bounds b = c.GetComponent<SpriteRenderer>().bounds;
            b.Expand(new Vector3(0.3f, -0.2f, 50f));
            foreach (SpriteRenderer r in others.Where(r => r.bounds.Intersects(b))) bad += " " + r.name + "@" + r.transform.position.x;
        }
        Check(bad == "", "nothing overlaps the " + cps.Length + " checkpoints" + bad);
    }

    static IEnumerator LowHealthScreen()
    {
        var red = GameObject.Find("DamageVignette").GetComponent<UnityEngine.UI.Image>();
        Stats.RestoreHealth(100f); Stats.LoseHealth(49f); yield return 1.2f;
        Check(red.color.a < 0.01f, "no red at 51 health, " + red.color.a);
        Stats.LoseHealth(1f); yield return 1.2f;
        var tint = GameObject.Find("LowHealthTint").GetComponent<UnityEngine.UI.Image>();
        float half = tint.color.a;
        Check(Stats.Health == 50f && red.color.a > 0.5f && half > 0.15f, "screen turns red at 50 health, edges " + red.color.a + " tint " + half);
        Stats.LoseHealth(40f); yield return 1.2f;
        float peak = 0f;
        for (int i = 0; i < 20; i++) { peak = Mathf.Max(peak, tint.color.a); yield return 0.05f; }
        Check(peak > half, "red deepens at 10 health, tint " + peak);
        Stats.RestoreHealth(100f); yield return 1.2f;
        Check(red.color.a < 0.01f && tint.color.a < 0.01f, "red clears after healing");
    }

    static LevelExit ExitPoint => Object.FindFirstObjectByType<LevelExit>();
    static bool Sounding(string clip) => Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None).Any(a => a.isPlaying && a.clip != null && a.clip.name == clip);
    static bool ShipVisible => ExitPoint.Arrival.GetComponent<SpriteRenderer>().enabled;

    static IEnumerator AwaitShip()
    {
        Check(ExitPoint.ShipCalled && ShipVisible && !ExitPoint.Arrival.Landed && !Flow.IsComplete, "extraction ship flies in, can't board yet");
        for (int i = 0; i < 100 && !Flow.IsComplete; i++) yield return 0.1f;
        Check(ExitPoint.Arrival.Settled && Flow.IsComplete, "boards once it has landed");
    }

    static IEnumerator WatchEntrance()
    {
        var entrance = Object.FindFirstObjectByType<PlayerEntrance>();
        var azur = Player.Visual.GetComponent<SpriteRenderer>();
        Check(!azur.enabled, "Azur hidden at first");
        bool kneeled = false;
        for (int i = 0; i < 160 && !entrance.Finished; i++)
        {
            kneeled |= Player.Kneeling && Player.IsGrounded;
            yield return 0.05f;
        }
        Check(entrance.Finished && azur.enabled && kneeled && !Player.Kneeling && Player.IsGrounded && Mathf.Abs(X - 4f) < 0.1f, "Azur drops in, kneels and rises, x " + X);
    }

    /// <summary>Lets the Level 1 landing play out without skipping it.</summary>
    static IEnumerator WatchArrival()
    {
        var ship = Object.FindObjectsByType<ShipArrival>(FindObjectsSortMode.None).OrderBy(s => s.transform.position.x).First();
        var azur = Player.Visual.GetComponent<SpriteRenderer>();
        Camera view = Camera.main;
        float left = view.transform.position.x - view.orthographicSize * view.aspect;
        Check(ship.GetComponent<SpriteRenderer>().bounds.max.x < left, "ship starts off screen");
        bool hidden = true;
        for (int i = 0; i < 200 && !ship.Landed; i++)
        {
            hidden &= !azur.enabled;
            yield return 0.05f;
        }
        Check(ship.Landed && hidden, "Azur stays hidden until the ship lands");
        Check(Object.FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None).Count(p => p.name.StartsWith("DustPuff")) >= 5, "landing dust");
        yield return 2f;
        Check(azur.enabled && Player.IsGrounded && Mathf.Abs(X - 8.2f) < 0.3f && Player.ControlLocked, "Azur dropped beside the ship, x " + X);
        Check(Vector2.Distance(ship.transform.position, new Vector2(6f, 2.1f)) < 0.01f && ship.transform.rotation == Quaternion.identity, "ship rests on the pad");
    }

    static IEnumerator LeaveTo(int level)
    {
        Keys();
        GameObject ship = GameObject.Find("jedi_cruiser");
        if (level == 1) // two ships in Level 1: the one you leave in is furthest right
            ship = Object.FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None).Where(r => r.name == "jedi_cruiser")
                .OrderByDescending(r => r.transform.position.x).First().gameObject;
        SpriteRenderer hull = ship != null ? ship.GetComponent<SpriteRenderer>() : null;
        float tailPast = -99f;
        for (int i = 0; i < 150 && Scene != SceneFlow.Levels[level]; i++)
        {
            if (i % 2 == 0) Keys(Key.Enter); else Keys();
            yield return 0.1f;
            if (hull == null || hull.gameObject.activeSelf) continue;
            Camera view = Camera.main;
            tailPast = ship.transform.position.x - 3f; // the ship is 6 units long
            tailPast -= view.transform.position.x + view.orthographicSize * view.aspect;
            hull = null;
        }
        Keys();
        if (ship != null || tailPast > -99f) Check(tailPast > 0f, "ship and tail fully off screen before the fade, by " + tailPast);
    }

    static IEnumerator KillAndCollect()
    {
        foreach (EnemyBase e in Enemies()) e.TakeDamage(Hit(999f));
        yield return 0.8f;
        yield return Collect();
    }

    static IEnumerator Collect()
    {
        foreach (Pickup p in Object.FindObjectsByType<Pickup>(FindObjectsSortMode.None).Where(p => p.name.StartsWith("MemoryChip")).ToArray())
        {
            if (p == null) continue;
            Teleport(p.transform.position.x, p.transform.position.y - 0.4f, 1);
            yield return 0.1f;
        }
    }

    static IEnumerator ClearWaves(string ambush)
    {
        Keys();
        EnemyWave wave = Object.FindObjectsByType<EnemyWave>(FindObjectsSortMode.None).First(w => w.name == ambush);
        for (int i = 0; i < 60 && !wave.Cleared; i++)
        {
            foreach (EnemyBase e in Enemies()) e.TakeDamage(Hit(999f));
            yield return 0.2f;
        }
        Check(wave.Started && wave.Cleared, ambush + " cleared, barrier down");
        yield return 0.2f;
        Refill();
    }

    /// <summary>Sprints right, jumping at edges and walls, and using the double jump at the top of each leap.</summary>
    static IEnumerator Travel(float x, float seconds, bool stopAtPit = false)
    {
        float until = Time.time + seconds;
        bool second = false, held = false; // a new jump needs the key released first
        while (X < x && Time.time < until && !Flow.IsComplete)
        {
            if (Stats.Health < 50f) Stats.RestoreHealth(100f);
            Vector2 p = Player.transform.position;
            bool gapAhead = !Physics2D.Raycast(p + new Vector2(0.7f, 0.3f), Vector2.down, 3f, GameLayers.GroundMask);
            bool wallAhead = Physics2D.Raycast(p + Vector2.up * 0.4f, Vector2.right, 1.2f, GameLayers.GroundMask);
            bool spikes = Physics2D.OverlapBoxAll(p + new Vector2(1.6f, 0.5f), new Vector2(1.6f, 0.8f), 0f).Any(c => c.GetComponent<Spikes>() != null);
            bool jump = false;
            if (Player.IsGrounded)
            {
                second = false;
                jump = !held && (gapAhead || wallAhead || spikes);
            }
            else if (Body.linearVelocity.y < 1f && !second && Game.DoubleJumpUnlocked && (gapAhead || wallAhead))
                second = jump = !held;
            else jump = held && Body.linearVelocity.y > 1f; // keep holding for a full-height jump
            held = jump;
            if (jump) Keys(Key.D, Key.LeftShift, Key.Space);
            else Keys(Key.D, Key.LeftShift);
            yield return 0.03f;
            if (stopAtPit && p.y < 0.5f) break;
        }
        Keys();
        yield return 0.2f;
    }
}
