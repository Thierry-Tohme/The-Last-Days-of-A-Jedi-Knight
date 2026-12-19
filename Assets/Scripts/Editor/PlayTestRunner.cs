using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Object = UnityEngine.Object;

/// <summary>
/// Runs a scripted test in Play mode using a virtual keyboard. A script is an IEnumerator that yields the number
/// of seconds to wait. Results go to the Console and Logs/&lt;name&gt;.txt.
/// </summary>
public static class PlayTestRunner
{
    static readonly string[] StateNames =
    {
        "Idle", "Run", "Sprint", "Jump", "Fall", "DoubleJump", "Crouch", "Block", "Heal", "Attack1", "Attack2", "Attack3",
        "Deflect", "Shoot", "Hurt", "Death", "Choked", "IdleBlaster", "RunBlaster", "JumpBlaster",
        "Walk", "Attack", "ForcePush", "Taunt", "Choke"
    };

    internal static PlayerStats Stats;
    internal static PlayerController Player;
    internal static PlayerCombat Combat;
    internal static Rigidbody2D Body;
    internal static float Peak;

    /// <summary>Animator states seen since the last Teleport, for the player and for Watched.</summary>
    internal static readonly HashSet<string> Seen = new HashSet<string>(), SeenOnWatched = new HashSet<string>();
    internal static Animator Watched;

    /// <summary>Set while testing scenes without a player, such as menus.</summary>
    internal static bool NoPlayer;

    static Keyboard _keyboard;
    static IEnumerator _script;
    static string _name;
    static float _waitUntil;
    static int _lastFrame, _failures, _checks;
    static InputSettings.BackgroundBehavior _oldBackground;
    static InputSettings.EditorInputBehaviorInPlayMode _oldEditorInput;

    static string LogPath => "Logs/" + _name + ".txt";

    internal static void Begin(string name, IEnumerator script)
    {
        if (_script != null) { Debug.LogWarning("A play test is already running."); return; }
        _name = name;
        _script = script;
        File.WriteAllText(LogPath, "");
        _failures = _checks = 0;
        _lastFrame = -1;
        _waitUntil = 0f;
        Watched = null;
        NoPlayer = false;
        Application.runInBackground = true;
        _oldBackground = InputSystem.settings.backgroundBehavior;
        _oldEditorInput = InputSystem.settings.editorInputBehaviorInPlayMode;
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        _keyboard = InputSystem.AddDevice<Keyboard>("TestKeyboard");
        Bind();
        EditorApplication.update += Tick;
    }

    static bool Bind()
    {
        Stats = Object.FindFirstObjectByType<PlayerStats>();
        if (Stats == null) return false;
        Player = Stats.GetComponent<PlayerController>();
        Combat = Stats.GetComponent<PlayerCombat>();
        Body = Stats.GetComponent<Rigidbody2D>();
        return true;
    }

    static void Tick()
    {
        if (!EditorApplication.isPlaying) { Finish("ABORTED"); return; }
        if (Time.frameCount == _lastFrame) return;
        _lastFrame = Time.frameCount;
        if (Stats == null && !Bind() && !NoPlayer) return; // the scene is reloading
        if (Stats != null)
        {
            Peak = Mathf.Max(Peak, Player.transform.position.y);
            Record(Player.Animator, Seen);
        }
        if (Watched != null) Record(Watched, SeenOnWatched);
        if (Time.time < _waitUntil) return;
        try
        {
            if (_script.MoveNext()) _waitUntil = Time.time + (float)_script.Current;
            else Finish("DONE");
        }
        catch (Exception e) { Finish("EXCEPTION " + e); }
    }

    static void Record(Animator animator, HashSet<string> into)
    {
        AnimatorStateInfo state = animator.GetCurrentAnimatorStateInfo(0);
        foreach (string n in StateNames) if (state.IsName(n)) into.Add(n);
    }

    static void Finish(string how)
    {
        EditorApplication.update -= Tick;
        _script = null;
        if (_keyboard != null && _keyboard.added) InputSystem.RemoveDevice(_keyboard);
        InputSystem.settings.backgroundBehavior = _oldBackground;
        InputSystem.settings.editorInputBehaviorInPlayMode = _oldEditorInput;
        string summary = how + ": " + (_checks - _failures) + "/" + _checks + " checks passed";
        File.AppendAllText(LogPath, summary + "\n");
        if (_failures > 0 || how != "DONE") Debug.LogWarning("[" + _name + "] " + summary + ", see " + LogPath);
        else Debug.Log("[" + _name + "] " + summary);
    }

    internal static void Check(bool ok, string what)
    {
        _checks++;
        if (!ok) _failures++;
        File.AppendAllText(LogPath, (ok ? "ok   " : "FAIL ") + what + "  [" + string.Join(",", Seen) + "]\n");
    }

    internal static void Keys(params Key[] keys) => InputSystem.QueueStateEvent(_keyboard, new KeyboardState(keys));

    internal static void Teleport(float x, int facing = 1) => Teleport(x, 2f, facing);

    internal static void Teleport(float x, float y, int facing)
    {
        Player.Teleport(new Vector2(x, y));
        Player.Face(facing);
        Peak = y;
        Seen.Clear();
    }

    internal static void Refill()
    {
        Stats.RestoreHealth(100f);
        Stats.RestoreForce(100f);
    }

    internal static DamageInfo Hit(float amount) =>
        new DamageInfo { Amount = amount, Unblockable = true, Direction = Vector2.left, Knockback = 3f };
}
