using System.Collections;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using static PlayTestRunner;

/// <summary>Checks every player ability. Open Phase2_Test, press Play, then run the menu item.</summary>
public static class Phase2PlayTest
{
    static PracticeDroid _dummy, _shooter;

    [MenuItem("Tools/Jedi/Phase 2/Run Play Test", true)]
    static bool CanRun() => EditorApplication.isPlaying && Object.FindFirstObjectByType<PracticeDroid>() != null;

    [MenuItem("Tools/Jedi/Phase 2/Run Play Test")]
    static void Run()
    {
        PracticeDroid[] droids = Object.FindObjectsByType<PracticeDroid>(FindObjectsSortMode.None);
        _dummy = droids.First(d => d.name == "Droid_Passive");
        _shooter = droids.First(d => d.name == "Droid_Shooter");
        Begin("Phase2PlayTest", Script());
    }

    static IEnumerator Script()
    {
        GameManager game = GameManager.Instance;

        // Movement
        Keys(); Teleport(4); yield return 0.5f;
        Check(Player.IsGrounded && Mathf.Abs(Player.transform.position.y - 2f) < 0.05f, "stands on the ground, y " + Player.transform.position.y);
        Keys(Key.D); yield return 0.5f;
        float run = Body.linearVelocity.x;
        Keys(Key.D, Key.LeftShift); yield return 0.3f;
        Check(run > 4.5f && Body.linearVelocity.x > 8f, "run " + run + ", sprint " + Body.linearVelocity.x);
        Keys(Key.A); yield return 0.4f;
        Check(Body.linearVelocity.x < -4.5f && Player.Facing == -1, "turns left");
        Keys(); yield return 0.3f;
        Check(Mathf.Abs(Body.linearVelocity.x) < 0.01f, "stops");

        // Jump
        Teleport(4); yield return 0.1f;
        Keys(Key.Space); yield return 0.45f;
        Keys(); yield return 0.7f;
        Check(Peak > 4.8f && Player.IsGrounded, "full jump height " + (Peak - 2f));
        Teleport(4); yield return 0.1f;
        Keys(Key.Space); yield return 0.06f;
        Keys(); yield return 0.8f;
        Check(Peak > 2.4f && Peak < 4.3f, "short hop height " + (Peak - 2f));

        // Double jump, then a third press that must do nothing
        Stats.RestoreForce(100f); Teleport(4); yield return 0.1f;
        float before = Stats.Force;
        Keys(Key.Space); yield return 0.4f;
        Keys(); yield return 0.05f;
        Keys(Key.Space); yield return 0.1f;
        float after = Stats.Force;
        yield return 0.3f;
        Keys(); yield return 0.05f;
        Keys(Key.Space); yield return 0.1f;
        Keys();
        Check(Seen.Contains("DoubleJump") && before - after > 14f && Stats.Force >= after, "one air jump, cost " + (before - after) + ", height " + (Peak - 2f));
        yield return 1.2f;

        // Two quick taps must still lift him higher than one held jump
        Stats.RestoreForce(100f); Teleport(4); yield return 0.4f;
        float start = Player.transform.position.y;
        Keys(Key.Space); yield return 0.05f;
        Keys(); yield return 0.2f;
        Keys(Key.Space); yield return 0.05f;
        Keys(); yield return 0.6f;
        Check(Peak - start > 3.1f, "tapped double jump height " + (Peak - start));
        yield return 0.6f;

        // Locks
        game.SetUnlocks(false, false); Teleport(4); yield return 0.1f;
        before = Stats.Force;
        Keys(Key.Space); yield return 0.35f;
        Keys(); yield return 0.05f;
        Keys(Key.Space); yield return 0.1f;
        Keys();
        Check(!Seen.Contains("DoubleJump") && Stats.Force >= before, "double jump locked");
        yield return 1f;
        Keys(Key.E); yield return 0.1f;
        Keys(); yield return 0.1f;
        Check(!Seen.Contains("Shoot"), "blaster locked");
        game.SetUnlocks(true, true);

        // Crouch
        Teleport(4); yield return 0.1f;
        Keys(Key.S); yield return 0.2f;
        Check(Player.IsCrouching && Seen.Contains("Crouch"), "crouch");
        Keys(); yield return 0.2f;
        Check(!Player.IsCrouching, "stands up");

        // Saber combo: 20 + 20 + 35
        Teleport(8.9f); yield return 0.1f;
        before = _dummy.Health;
        for (int i = 0; i < 3; i++)
        {
            Keys(Key.J); yield return 0.1f;
            Keys(); yield return 0.13f;
        }
        yield return 0.7f;
        Check(Mathf.Approximately(before - _dummy.Health, 75f) && Seen.Contains("Attack3"), "combo damage " + (before - _dummy.Health));
        Combat.ActivateSaberBoost(); yield return 0.1f;
        Keys(Key.J); yield return 0.1f;
        Keys(); yield return 0.4f;
        Check(Combat.BoostRemaining > 11f && Mathf.Approximately(_dummy.Health, -10f), "boosted swing does 35, droid left at " + _dummy.Health);
        yield return 4f;
        Check(_dummy.Health <= 0f, "defeated droid stays down");
        _dummy.ReviveForTest();

        // Blaster
        Teleport(5); yield return 0.1f;
        before = _dummy.Health;
        Keys(Key.E); yield return 0.1f;
        Keys(); yield return 0.6f;
        Check(Mathf.Approximately(before - _dummy.Health, 15f) && !Combat.BlasterEquipped, "quick shot damage " + (before - _dummy.Health));
        Keys(Key.Q); yield return 0.1f;
        Keys(); yield return 0.1f;
        Check(Combat.BlasterEquipped && Seen.Contains("IdleBlaster"), "Q draws blaster");
        Keys(Key.K); yield return 0.4f;
        Check(!Combat.IsBlocking && Combat.BlasterEquipped && !Seen.Contains("Block"), "no blocking with blaster drawn");
        Keys(Key.K, Key.Digit1); yield return 0.3f;
        Check(Combat.IsBlocking && Seen.Contains("Block"), "blocking works again with saber drawn");
        float held = Player.transform.position.x, floor = Player.transform.position.y;
        Keys(Key.K, Key.D, Key.LeftShift); yield return 0.5f;
        Check(Combat.IsBlocking && Mathf.Abs(Player.transform.position.x - held) < 0.02f, "blocking stops walking and sprinting");
        Keys(Key.K, Key.Space); yield return 0.15f;
        Check(Combat.IsBlocking && Player.transform.position.y - floor < 0.05f, "blocking stops jumping");
        Keys(Key.K, Key.A); yield return 0.2f;
        Check(Combat.IsBlocking && Player.Facing == -1 && Mathf.Abs(Player.transform.position.x - held) < 0.02f, "can still turn while blocking");
        Keys(Key.D); yield return 0.4f;
        Check(Player.transform.position.x > held + 0.5f, "moves again after releasing block");
        Keys(); yield return 0.1f;
        Keys(Key.Q); yield return 0.1f;
        Keys(); yield return 0.1f;
        before = _dummy.Health;
        Keys(Key.J); yield return 0.1f;
        Keys(); yield return 0.6f;
        Check(Mathf.Approximately(before - _dummy.Health, 15f), "attack key fires drawn blaster");
        Keys(Key.Digit1); yield return 0.1f;
        Keys();
        Check(!Combat.BlasterEquipped, "1 draws saber");

        // Heal, with movement and block held to prove they are locked
        Refill(); Stats.TakeDamage(Hit(50f)); yield return 0.1f;
        Check(Mathf.Approximately(Stats.Health, 50f) && Seen.Contains("Hurt"), "hurt, health " + Stats.Health);
        yield return 0.9f;
        float x = Player.transform.position.x, force = Stats.Force;
        before = Stats.Health;
        Keys(Key.H); yield return 0.1f;
        Keys(Key.H, Key.D, Key.K); yield return 0.9f;
        Check(Player.IsHealing && !Combat.IsBlocking && Mathf.Abs(Player.transform.position.x - x) < 0.05f, "meditation locks movement and block");
        Check(Stats.Health > before + 9f && Stats.Force < force - 15f, "health " + before + " to " + Stats.Health + ", force " + force + " to " + Stats.Force);
        Keys(Key.H); Stats.TakeDamage(Hit(5f)); yield return 0.8f;
        Check(!Player.IsHealing, "damage interrupts meditation");
        Keys(); yield return 0.3f;

        // Enemy bolts: unblocked, deflected, from behind
        Refill(); Teleport(24); yield return 2.8f;
        Check(Stats.Health < 100f, "unblocked bolt hurts, health " + Stats.Health);
        yield return 0.7f;
        Teleport(24); Keys(Key.K); yield return 0.1f;
        Refill(); before = _shooter.Health; yield return 3.4f;
        Check(Mathf.Approximately(Stats.Health, 100f) && _shooter.Health < before && Seen.Contains("Deflect"),
            "deflect: health " + Stats.Health + ", shooter " + before + " to " + _shooter.Health + ", force " + Stats.Force);
        Teleport(24, -1); Stats.RestoreForce(100f); yield return 2.8f;
        Check(Stats.Health < 100f, "can't block from behind, health " + Stats.Health);
        Keys(); yield return 0.7f;

        // Melee block and guard break
        Teleport(39.8f); Keys(Key.K); Refill(); yield return 2.5f;
        Check(Mathf.Approximately(Stats.Health, 100f) && Stats.Force < 80f, "melee block, health " + Stats.Health + ", force " + Stats.Force);
        Stats.DrainForce(Stats.Force - 1f); yield return 0.4f;
        Check(!Combat.IsBlocking, "guard breaks with no force");
        yield return 2.5f;
        Check(Stats.Health < 100f, "hit after guard break, health " + Stats.Health);
        Keys(); yield return 0.6f;

        // Ledge that needs a double jump, then camera limits
        Refill(); Teleport(43.2f); yield return 0.1f;
        Keys(Key.Space); yield return 0.4f;
        Keys(); yield return 0.04f;
        Keys(Key.Space, Key.D); yield return 0.9f;
        Keys(); yield return 0.4f;
        Check(Player.transform.position.y > 6.9f, "reaches high ledge, y " + Player.transform.position.y);
        Camera cam = Camera.main;
        float half = cam.orthographicSize * cam.aspect;
        Teleport(0.5f); yield return 1.5f;
        Check(cam.transform.position.x - half > -0.01f, "camera stops at left edge " + (cam.transform.position.x - half));
        Teleport(59.5f); yield return 1.5f;
        Check(cam.transform.position.x + half < 60.01f, "camera stops at right edge " + (cam.transform.position.x + half));

        // Death and respawn
        Teleport(5); Stats.TakeDamage(Hit(500f)); yield return 1f;
        Check(Stats.IsDead && Seen.Contains("Death"), "dies at 0 health");
        yield return 1.5f;
        Check(!Stats.IsDead && Mathf.Approximately(Stats.Health, 100f), "respawns");
    }
}
