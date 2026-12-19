using System.Collections.Generic;
using UnityEngine;

/// <summary>One-line sound playback: Sfx.Play(SoundId.Jump). Clips come from Resources/SoundLibrary.</summary>
public static class Sfx
{
    const int Voices = 12;

    static Dictionary<SoundId, SoundLibrary.Entry> _entries;
    static AudioSource[] _sources;
    static int _next;
    static readonly Dictionary<AudioClip, AudioClip> _loops = new Dictionary<AudioClip, AudioClip>();

    // Statics survive between plays when domain reload is disabled in Project Settings.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        _entries = null;
        _sources = null;
        _next = 0;
        _loops.Clear();
    }

    public static void Play(SoundId id)
    {
        if (!Pick(id, out SoundLibrary.Entry entry, out AudioClip clip)) return;

        if (_sources == null || _sources[0] == null) CreateSources();
        AudioSource source = _sources[_next];
        _next = (_next + 1) % Voices;
        source.pitch = Random.Range(entry.minPitch, entry.maxPitch);
        source.PlayOneShot(clip, entry.volume);
    }

    /// <summary>Repeats a sound on the caller's own source until the caller stops it.</summary>
    public static void PlayLoop(SoundId id, AudioSource source)
    {
        if (!Pick(id, out SoundLibrary.Entry entry, out AudioClip clip)) return;
        if (!_loops.TryGetValue(clip, out AudioClip loop) || loop == null) _loops[clip] = loop = TrimSilence(clip);
        Begin(source, loop, entry, true);
    }

    /// <summary>Plays a sound once on the caller's own source. Returns how many seconds it lasts, or 0 if the slot is empty.</summary>
    public static float PlayOn(SoundId id, AudioSource source)
    {
        if (!Pick(id, out SoundLibrary.Entry entry, out AudioClip clip)) return 0f;
        Begin(source, clip, entry, false);
        return clip.length / source.pitch;
    }

    static void Begin(AudioSource source, AudioClip clip, SoundLibrary.Entry entry, bool loop)
    {
        source.clip = clip;
        source.volume = entry.volume;
        source.pitch = Random.Range(entry.minPitch, entry.maxPitch);
        source.loop = loop;
        source.Play();
    }

    static bool Pick(SoundId id, out SoundLibrary.Entry entry, out AudioClip clip)
    {
        clip = null;
        if (_entries == null) Load();
        if (!_entries.TryGetValue(id, out entry) || entry.clips == null || entry.clips.Length == 0) return false;
        clip = entry.clips[Random.Range(0, entry.clips.Length)];
        return clip != null;
    }

    /// <summary>Copy without the quiet start and end, which would leave gaps between repeats.</summary>
    static AudioClip TrimSilence(AudioClip clip)
    {
        if (clip.loadType != AudioClipLoadType.DecompressOnLoad) return clip; // samples can't be read
        var data = new float[clip.samples * clip.channels];
        if (!clip.GetData(data, 0)) return clip;

        float peak = 0f;
        foreach (float s in data) peak = Mathf.Max(peak, Mathf.Abs(s));
        int first = System.Array.FindIndex(data, s => Mathf.Abs(s) > peak * 0.02f) / clip.channels;
        int last = System.Array.FindLastIndex(data, s => Mathf.Abs(s) > peak * 0.02f) / clip.channels;
        if (peak <= 0f || last <= first) return clip;

        var part = new float[(last - first + 1) * clip.channels];
        System.Array.Copy(data, first * clip.channels, part, 0, part.Length);
        AudioClip trimmed = AudioClip.Create(clip.name + " (loop)", last - first + 1, clip.channels, clip.frequency, false);
        trimmed.SetData(part, 0);
        return trimmed;
    }

    static void Load()
    {
        _entries = new Dictionary<SoundId, SoundLibrary.Entry>();
        var library = Resources.Load<SoundLibrary>("SoundLibrary");
        if (library == null) return;
        foreach (SoundLibrary.Entry e in library.entries) _entries[e.id] = e;
    }

    static void CreateSources()
    {
        var go = new GameObject("Sfx");
        Object.DontDestroyOnLoad(go);
        _sources = new AudioSource[Voices];
        for (int i = 0; i < Voices; i++)
        {
            _sources[i] = go.AddComponent<AudioSource>();
            _sources[i].playOnAwake = false;
        }
    }
}
