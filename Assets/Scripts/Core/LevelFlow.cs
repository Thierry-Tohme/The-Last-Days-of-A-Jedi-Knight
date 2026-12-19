using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>
/// Runs one level from start to finish: title card, intro dialogue, objectives, pause, Game Over and moving on.
/// Place one per level next to the LevelUI prefab.
/// </summary>
public class LevelFlow : MonoBehaviour
{
    public enum Goal { ClearAndCollect, BaseAssault, Escape, SurviveBoss }

    [Serializable]
    public class Line
    {
        public string speaker;
        [TextArea] public string text;
    }

    [SerializeField] Goal goal;
    [SerializeField] LevelUI ui;
    [SerializeField] Line[] intro = new Line[0];
    [SerializeField] Line[] outro = new Line[0];
    [Tooltip("Boss level only: shown as the fight starts, without stopping the game.")]
    [SerializeField] Line bossLine;

    [Tooltip("Optional: a ship that flies in and drops Azur off before the intro dialogue.")]
    [SerializeField] ShipArrival arrival;
    [Tooltip("Optional: a dramatic entrance before the intro dialogue.")]
    [SerializeField] PlayerEntrance entrance;

    [Header("Base assault")]
    [SerializeField] BaseDoor gate;
    [SerializeField] EnemyBase[] commandRoom = new EnemyBase[0];

    [Header("Timing")]
    [SerializeField] float cardTime = 1.8f;
    [SerializeField] float gameOverDelay = 1.3f;

    public static LevelFlow Current { get; private set; }

    public bool IsPaused { get; private set; }
    public bool IsPlaying { get; private set; }
    public bool IsComplete { get; private set; }
    public LevelUI UI => ui;

    PlayerStats _stats;
    PlayerController _player;
    BossVader _boss;
    InputAction _pause, _jump, _attack;
    float _nextObjectiveCheck;
    bool _areaCleared;
    bool _gameOver;

    // Statics survive between plays when domain reload is disabled in Project Settings.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => Current = null;

    void Awake()
    {
        Current = this;
        SceneFlow.EnsureEventSystem();
        InputActionMap map = InputSystem.actions.FindActionMap("Player", true);
        _pause = map.FindAction("Pause", true);
        _jump = map.FindAction("Jump", true);
        _attack = map.FindAction("Attack", true);
    }

    void OnDestroy()
    {
        if (Current == this) Current = null;
    }

    IEnumerator Start()
    {
        _stats = FindFirstObjectByType<PlayerStats>();
        _player = _stats.GetComponent<PlayerController>();
        _boss = FindFirstObjectByType<BossVader>();
        _stats.Died += () => StartCoroutine(GameOver());
        if (_boss != null) _boss.FinaleCompleted += () => StartCoroutine(Finale());
        else GameManager.Instance.AllEnemiesCleared += OnAreaCleared; // Vader can't be beaten, so his level has no such moment

        ui.ResumeButton.onClick.AddListener(() => SetPaused(false));
        ui.RetryButton.onClick.AddListener(Retry);
        foreach (var b in ui.RestartButtons) b.onClick.AddListener(() => SceneFlow.Load(SceneManager.GetActiveScene().name));
        foreach (var b in ui.MenuButtons) b.onClick.AddListener(() => SceneFlow.Load(SceneFlow.MainMenu));

        int index = Array.IndexOf(SceneFlow.Levels, SceneManager.GetActiveScene().name);
        if (index > SceneFlow.HighestLevel) SceneFlow.HighestLevel = index;

        _player.ControlLocked = true;
        if (arrival != null) arrival.Board(_player);
        if (entrance != null) entrance.Prepare(_player);
        ui.ShowCard(true);
        yield return WaitOrSkip(cardTime);
        ui.ShowCard(false);
        yield return ui.FadeTo(0f, 0.6f);
        if (arrival != null) yield return arrival.Arrive(_player, SkipPressed);
        if (entrance != null) yield return entrance.Play(_player, SkipPressed);
        yield return Talk(intro);
        yield return new WaitForSeconds(0.15f); // so the key that closed the dialogue doesn't also make Azur jump
        _player.ControlLocked = false;
        IsPlaying = true;
        if (_boss != null) StartCoroutine(BossLine());
    }

    void Update()
    {
        if (_pause.WasPressedThisFrame() && !_gameOver && !IsComplete) SetPaused(!IsPaused);
        if (!IsPlaying || IsComplete || Time.time < _nextObjectiveCheck) return;
        _nextObjectiveCheck = Time.time + 0.2f;
        ui.SetObjective(Objective());
    }

    /// <summary>Plays the area-cleared sound once per level, when the last enemy falls.</summary>
    void OnAreaCleared()
    {
        if (_areaCleared) return;
        // The counter also reaches 0 between ambushes. Enemies still waiting to appear are switched off in the scene.
        foreach (EnemyBase e in FindObjectsByType<EnemyBase>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (!e.IsDead) return;
        _areaCleared = true;
        Sfx.Play(SoundId.AreaCleared);
    }

    // ---- Objectives

    bool RoomClear => Array.TrueForAll(commandRoom, e => e == null || e.IsDead);

    public bool CanExit
    {
        get
        {
            switch (goal)
            {
                case Goal.ClearAndCollect: return GameManager.Instance.EnemiesRemaining == 0 && GameManager.Instance.HasAllChips;
                case Goal.BaseAssault: return gate.IsOpen && RoomClear;
                case Goal.Escape: return true; // wave barriers guard the way
                default: return false;
            }
        }
    }

    public string Objective()
    {
        GameManager game = GameManager.Instance;
        string chips = game.MemoryChips + "/" + game.MemoryChipsRequired;
        switch (goal)
        {
            case Goal.ClearAndCollect:
                if (game.EnemiesRemaining > 0) return "Defeat all droids and recover their memory chips (" + chips + ")";
                return game.HasAllChips ? "Enemy base located. Reach the extraction ship" : "Recover the remaining memory chips (" + chips + ")";
            case Goal.BaseAssault:
                if (!gate.IsOpen) return game.HasAllChips ? "Security code complete. Open the base gate" : "Recover memory chips for the gate's security code (" + chips + ")";
                return RoomClear ? "Access the command console" : "Clear the command room";
            case Goal.Escape:
                return "Fight your way to your starfighter";
            default:
                return _boss != null && _boss.FinaleStarted ? "" : "Survive";
        }
    }

    /// <summary>Called by LevelExit when the player reaches it.</summary>
    public void Complete(LevelExit exit)
    {
        if (IsComplete || !IsPlaying || _stats.IsDead) return;
        IsComplete = true;
        StartCoroutine(Leave(exit));
    }

    IEnumerator Leave(LevelExit exit)
    {
        _player.ControlLocked = true;
        _player.GetComponent<PlayerCombat>().Interrupt();
        _stats.MakeInvulnerable(120f);
        ui.SetObjective("");
        Sfx.Play(SoundId.LevelComplete);
        yield return Talk(outro);
        yield return exit.Depart(_player);
        yield return ui.FadeTo(1f, 1f);
        SceneFlow.Load(SceneFlow.After(SceneManager.GetActiveScene().name));
    }

    // ---- Dialogue

    IEnumerator Talk(Line[] lines)
    {
        var blips = new TypewriterBlips();
        foreach (Line line in lines)
        {
            ui.ShowDialogue(line.speaker, line.text, true);
            blips.Begin(line.text);
            yield return null;
            for (float t = 0f; t < 12f; t += Time.deltaTime)
            {
                ui.RevealDialogue(Mathf.FloorToInt(t * 45f));
                blips.Reveal(Mathf.FloorToInt(t * 45f));
                if (SkipPressed())
                {
                    blips.Stop();
                    if (t * 45f >= line.text.Length) break;
                    t = line.text.Length / 45f; // first press finishes the text, the next moves on
                }
                yield return null;
            }
        }
        ui.HideDialogue();
    }

    bool SkipPressed()
    {
        if (IsPaused) return false;
        Keyboard k = Keyboard.current;
        return _jump.WasPressedThisFrame() || _attack.WasPressedThisFrame() || k != null && k.enterKey.wasPressedThisFrame;
    }

    IEnumerator WaitOrSkip(float seconds)
    {
        for (float t = 0f; t < seconds && !SkipPressed(); t += Time.deltaTime) yield return null;
    }

    // ---- Boss

    IEnumerator BossLine()
    {
        while (!_boss.FightStarted) yield return null;
        ui.ShowDialogue(bossLine.speaker, bossLine.text, false);
        ui.RevealDialogue(int.MaxValue);
        yield return new WaitForSeconds(3f);
        ui.HideDialogue();
    }

    IEnumerator Finale()
    {
        IsComplete = true;
        yield return ui.FadeTo(1f, 2.5f);
        SceneFlow.Load(SceneFlow.Ending);
    }

    // ---- Pause and Game Over

    public void SetPaused(bool paused)
    {
        IsPaused = paused;
        Time.timeScale = paused ? 0f : 1f;
        ui.ShowPause(paused);
    }

    IEnumerator GameOver()
    {
        _gameOver = true;
        yield return new WaitForSeconds(gameOverDelay);
        ui.ShowGameOver(true);
    }

    void Retry()
    {
        _gameOver = false;
        ui.ShowGameOver(false);
        _stats.GetComponent<PlayerRespawn>().ReviveAtCheckpoint();
        _stats.MakeInvulnerable(1.5f);
    }
}
