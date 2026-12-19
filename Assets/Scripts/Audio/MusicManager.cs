using System;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Looping music for each scene. When the scene changes, the old and new tracks overlap in a crossfade. Created automatically from
/// Resources/MusicManager and kept between scenes, so don't place one in a scene. Empty tracks are silent.
/// The main menu's sound button mutes it along with everything else.
/// </summary>
public class MusicManager : MonoBehaviour
{
    [Serializable]
    public class Track
    {
        public string scene;
        [Tooltip("File name the Rebind Audio Folder menu looks for.")]
        public string fileName;
        public AudioClip clip;
        [Range(0f, 1f)] public float volume = 0.45f;
    }

    public Track[] tracks = new Track[0];
    [SerializeField] float crossfadeTime = 1.5f;

    public static MusicManager Instance { get; private set; }

    /// <summary>While this object exists, the scene's music stays silent. It starts from the top once set to null.</summary>
    public static UnityEngine.Object HeldBy { get; set; }

    /// <summary>While this object exists, the music is turned down so a cutscene sound stands out. Set to null to bring it back.</summary>
    public static UnityEngine.Object DuckedBy { get; set; }

    const float DuckLevel = 0.3f, DuckTime = 0.5f;

    public AudioClip Playing => _current.isPlaying ? _current.clip : null;

    AudioSource _current, _previous;
    float _volume, _fadeFrom;
    float _in, _out; // fade positions, 0 to 1
    float _duck = 1f;

    /// <summary>A scene sound that is fading out after its own scene object has stopped.</summary>
    class Ending
    {
        public AudioSource source;
        public float from, left;
    }

    readonly Ending[] _endings = new Ending[4];

    // Statics survive between plays when domain reload is disabled in Project Settings.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        Instance = null;
        HeldBy = null;
        DuckedBy = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        var prefab = Resources.Load<MusicManager>("MusicManager");
        if (prefab == null || Instance != null) return;
        Instance = Instantiate(prefab);
        Instance.name = "MusicManager";
        DontDestroyOnLoad(Instance.gameObject);
        Instance.PlayFor(SceneManager.GetActiveScene().name);
    }

    void Awake()
    {
        _current = NewSource(gameObject);
        _previous = NewSource(gameObject);
        var endings = new GameObject("SceneSoundFades");
        endings.transform.SetParent(transform);
        for (int i = 0; i < _endings.Length; i++) _endings[i] = new Ending { source = NewSource(endings) };
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    void OnDestroy() => SceneManager.sceneLoaded -= OnSceneLoaded;

    static AudioSource NewSource(GameObject on)
    {
        var source = on.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = true;
        source.volume = 0f;
        source.priority = 0; // never dropped when many effects play at once
        return source;
    }

    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode == LoadSceneMode.Single) PlayFor(scene.name);
    }

    /// <summary>Starts this scene's track from silence while the last scene's track fades out under it.</summary>
    void PlayFor(string scene)
    {
        Track track = Array.Find(tracks, t => t.scene == scene);
        AudioClip clip = track != null ? track.clip : null;
        if (_current.clip == clip) return; // same track, e.g. restarting a level

        (_current, _previous) = (_previous, _current);
        _fadeFrom = _previous.volume;
        _out = 1f;
        _volume = clip != null ? track.volume : 0f;
        if (clip != null && _current.clip == clip && _current.isPlaying)
        {
            // Going straight back while that track was still fading out: bring it up again from where it is.
            _in = Mathf.Asin(Mathf.Clamp01(_current.volume / _volume)) * 2f / Mathf.PI;
            return;
        }
        _in = 0f;
        _current.Stop();
        _current.clip = clip;
        _current.volume = 0f;
        if (clip != null && HeldBy == null) _current.Play();
    }

    void Update()
    {
        // Loading a scene makes one very long frame, which would otherwise skip most of the fade.
        float step = Mathf.Min(Time.unscaledDeltaTime, 0.04f) / Mathf.Max(0.01f, crossfadeTime);

        bool held = HeldBy != null;
        if (!held && _current.clip != null && !_current.isPlaying) _current.Play();
        _in = Mathf.MoveTowards(_in, held ? 0f : 1f, step);
        _duck = Mathf.MoveTowards(_duck, DuckedBy != null ? DuckLevel : 1f, step * crossfadeTime / DuckTime);
        _current.volume = _volume * Curve(_in) * _duck;
        if (held && _in <= 0f) _current.Stop();

        if (_previous.clip != null)
        {
            _out = Mathf.MoveTowards(_out, 0f, step);
            _previous.volume = _fadeFrom * Curve(_out);
            if (_out <= 0f)
            {
                _previous.Stop();
                _previous.clip = null;
            }
        }

        foreach (Ending e in _endings)
        {
            if (e.source.clip == null) continue;
            e.left = Mathf.MoveTowards(e.left, 0f, step);
            e.source.volume = e.from * Curve(e.left);
            if (e.left > 0f) continue;
            e.source.Stop();
            e.source.clip = null;
        }
    }

    /// <summary>Equal power: two overlapping tracks keep a steady loudness instead of dipping halfway.</summary>
    static float Curve(float t) => Mathf.Sin(t * Mathf.PI * 0.5f);

    /// <summary>Call before loading a scene: looping sounds in the old scene fade out instead of being cut off.</summary>
    public static void FadeOutSceneLoops()
    {
        if (Instance == null) return;
        foreach (AudioSource source in FindObjectsByType<AudioSource>(FindObjectsSortMode.None))
            if (source.loop && source.gameObject.scene != Instance.gameObject.scene) FadeOut(source);
    }

    /// <summary>Stops a sound, while a copy that survives scene changes carries on from the same point and fades out.</summary>
    public static void FadeOut(AudioSource source)
    {
        int at = source.timeSamples; // 0 while it is only scheduled, so there is nothing to fade yet
        if (Instance != null && source.isPlaying && at > 0 && source.volume > 0f)
        {
            Ending free = Array.Find(Instance._endings, e => e.source.clip == null);
            if (free != null)
            {
                free.source.clip = source.clip;
                free.source.loop = source.loop;
                free.source.pitch = source.pitch;
                free.source.volume = free.from = source.volume;
                free.left = 1f;
                free.source.Play();
                free.source.timeSamples = at;
            }
        }
        source.Stop();
    }
}