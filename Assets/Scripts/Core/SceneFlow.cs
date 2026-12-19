using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;

/// <summary>Scene names, loading and saved progress. Every scene here must be in Build Settings.</summary>
public static class SceneFlow
{
    public const string MainMenu = "MainMenu";
    public const string Ending = "Ending";
    public static readonly string[] Levels = { "Level1_HelpArrived", "Level2_CounterAttack", "Level3_Order66", "Level4_TheFallenOne" };

    public const string ProgressKey = "HighestLevel";

    /// <summary>Furthest level reached, from 0. Used by Continue on the main menu.</summary>
    public static int HighestLevel
    {
        get => Mathf.Clamp(PlayerPrefs.GetInt(ProgressKey, 0), 0, Levels.Length - 1);
        set
        {
            PlayerPrefs.SetInt(ProgressKey, value);
            PlayerPrefs.Save();
        }
    }

    public static void Load(string scene)
    {
        MusicManager.FadeOutSceneLoops();
        Time.timeScale = 1f;
        SceneManager.LoadScene(scene);
    }

    /// <summary>The level after this one, or the ending after the last.</summary>
    public static string After(string scene)
    {
        int i = Array.IndexOf(Levels, scene);
        return i >= 0 && i + 1 < Levels.Length ? Levels[i + 1] : Ending;
    }

    /// <summary>Buttons need an EventSystem; this makes one if the scene has none.</summary>
    public static void EnsureEventSystem()
    {
        if (UnityEngine.Object.FindFirstObjectByType<EventSystem>() != null) return;
        var go = new GameObject("EventSystem", typeof(EventSystem));
        go.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();
    }
}
