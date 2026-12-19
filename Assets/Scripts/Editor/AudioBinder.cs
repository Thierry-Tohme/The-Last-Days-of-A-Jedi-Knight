using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Connects the files in Assets/Audio to the game by name: Jump.wav, or Jump_01.wav and Jump_02.wav for variations.
/// Safe to run again after adding files. Slots with no matching file keep what they have.
/// </summary>
public static class AudioBinder
{
    const string Folder = "Assets/Audio";
    const string LibraryPath = "Assets/ScriptableObjects/Resources/SoundLibrary.asset";
    const string MusicPath = "Assets/ScriptableObjects/Resources/MusicManager.prefab";
    const string BossScene = "Assets/Scenes/Level4_TheFallenOne.unity";

    static readonly string[,] Music =
    {
        { "MainMenu", "Music_MainMenu" }, { "Level1_HelpArrived", "Music_Level1" }, { "Level2_CounterAttack", "Music_Level2" },
        { "Level3_Order66", "Music_Level3" }, { "Level4_TheFallenOne", "Music_VaderBoss" }, { "Ending", "Music_Ending" }
    };

    [MenuItem("Tools/Jedi/Rebind Audio Folder")]
    public static void Rebind()
    {
        if (EditorApplication.isPlaying) { Debug.LogWarning("Leave Play mode before rebinding audio."); return; }
        Directory.CreateDirectory(Folder);
        AssetDatabase.Refresh();
        ILookup<string, AudioClip> clips = LoadClips();
        var empty = new List<string>();
        BindLibrary(clips, empty);
        BindMusic(clips, empty);
        AssetDatabase.SaveAssets();
        BindEntrances();
        Debug.Log("Audio bound from " + Folder + ". " + (empty.Count == 0 ? "Every slot has a sound." : "Still empty: " + string.Join(", ", empty)));
    }

    /// <summary>Clips by slot name, without any _01 style ending.</summary>
    static ILookup<string, AudioClip> LoadClips()
    {
        string[] paths = AssetDatabase.FindAssets("t:AudioClip", new[] { Folder }).Select(AssetDatabase.GUIDToAssetPath).Distinct().OrderBy(p => p).ToArray();
        foreach (string path in paths.Where(p => Path.GetFileName(p).StartsWith("Music_", System.StringComparison.OrdinalIgnoreCase))) Stream(path);
        return paths.ToLookup(SlotName, AssetDatabase.LoadAssetAtPath<AudioClip>, System.StringComparer.OrdinalIgnoreCase);
    }

    static string SlotName(string path) => Regex.Replace(Path.GetFileNameWithoutExtension(path), @"_\d+$", "");

    /// <summary>Long tracks play from disk instead of filling memory.</summary>
    static void Stream(string path)
    {
        var importer = (AudioImporter)AssetImporter.GetAtPath(path);
        AudioImporterSampleSettings settings = importer.defaultSampleSettings;
        if (settings.loadType == AudioClipLoadType.Streaming) return;
        settings.loadType = AudioClipLoadType.Streaming;
        importer.defaultSampleSettings = settings;
        importer.SaveAndReimport();
    }

    static void BindLibrary(ILookup<string, AudioClip> clips, List<string> empty)
    {
        var library = AssetDatabase.LoadAssetAtPath<SoundLibrary>(LibraryPath);
        library.AddMissingEntries();
        foreach (SoundLibrary.Entry entry in library.entries)
        {
            string slot = entry.id.ToString();
            entry.clips = (entry.clips ?? new AudioClip[0]).Where(c => c != null).ToArray(); // drop deleted files
            if (clips.Contains(slot))
            {
                // Clips assigned by hand from other folders stay.
                var others = entry.clips.Where(c => !AssetDatabase.GetAssetPath(c).StartsWith(Folder + "/"));
                entry.clips = others.Concat(clips[slot]).ToArray();
            }
            if (entry.clips.Length == 0) empty.Add(slot);
        }
        EditorUtility.SetDirty(library);
    }

    static void BindMusic(ILookup<string, AudioClip> clips, List<string> empty)
    {
        if (!File.Exists(MusicPath))
        {
            var temp = new GameObject("MusicManager", typeof(MusicManager));
            PrefabUtility.SaveAsPrefabAsset(temp, MusicPath);
            Object.DestroyImmediate(temp);
        }
        var music = AssetDatabase.LoadAssetAtPath<MusicManager>(MusicPath);
        for (int i = 0; i < Music.GetLength(0); i++)
        {
            string scene = Music[i, 0], file = Music[i, 1];
            MusicManager.Track track = System.Array.Find(music.tracks, t => t.scene == scene);
            if (track == null) ArrayUtility.Add(ref music.tracks, track = new MusicManager.Track { scene = scene, fileName = file });
            if (clips.Contains(track.fileName)) track.clip = clips[track.fileName].First();
            if (track.clip == null) empty.Add(track.fileName);
        }
        EditorUtility.SetDirty(music);
    }

    /// <summary>Makes sure Level 4 has its three sound objects, linked to the entrances and holding their clips.</summary>
    static void BindEntrances()
    {
        Scene scene = SceneManager.GetSceneByPath(BossScene);
        if (scene.isLoaded)
        {
            bool unsaved = scene.isDirty;
            if (!BindEntrances(scene)) return;
            if (unsaved) Debug.Log("Level 4 already had unsaved changes. Save it to keep the new entrance sounds.");
            else EditorSceneManager.SaveScene(scene);
            return;
        }

        // Opened on its own, because two scenes at once would double the global light.
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            Debug.LogWarning("Entrance sounds in Level 4 were not checked. Run Rebind Audio Folder again when ready.");
            return;
        }
        SceneSetup[] before = EditorSceneManager.GetSceneManagerSetup();
        scene = EditorSceneManager.OpenScene(BossScene);
        if (BindEntrances(scene)) EditorSceneManager.SaveScene(scene);
        if (before.Length > 0 && before.All(s => s.path != "")) EditorSceneManager.RestoreSceneManagerSetup(before);
    }

    static bool BindEntrances(Scene scene)
    {
        ILookup<string, AudioClip> clips = LoadClips(); // again, since opening a scene can unload them
        bool changed = BindEntrance<PlayerEntrance>(scene, "AzurEntranceSfx", clips["AzurEntrance"].FirstOrDefault(), "sound");
        changed |= BindEntrance<BossEntrance>(scene, "VaderEntranceSfx", clips["VaderEntrance"].FirstOrDefault(), "sound");
        changed |= BindEntrance<BossEntrance>(scene, "VaderEntranceChoirSfx", clips["VaderEntranceChoir"].FirstOrDefault(), "choir");
        if (changed) EditorSceneManager.MarkSceneDirty(scene);
        return changed;
    }

    static bool BindEntrance<T>(Scene scene, string name, AudioClip clip, string field) where T : Entrance
    {
        T entrance = scene.GetRootGameObjects().Select(r => r.GetComponentInChildren<T>(true)).FirstOrDefault(e => e != null);
        if (entrance == null) return false;
        bool changed = false;

        GameObject emitter = scene.GetRootGameObjects().FirstOrDefault(r => r.name == name);
        if (emitter == null)
        {
            emitter = new GameObject(name, typeof(AudioSource), typeof(EntranceSfx));
            SceneManager.MoveGameObjectToScene(emitter, scene);
            var created = emitter.GetComponent<AudioSource>();
            created.playOnAwake = false;
            created.volume = 0.85f;
            changed = true;
        }

        var source = emitter.GetComponent<AudioSource>();
        if (clip != null && source.clip != clip)
        {
            source.clip = clip;
            changed = true;
        }

        var data = new SerializedObject(entrance);
        SerializedProperty link = data.FindProperty(field);
        if (link.objectReferenceValue == null)
        {
            link.objectReferenceValue = emitter.GetComponent<EntranceSfx>();
            data.ApplyModifiedPropertiesWithoutUndo();
            changed = true;
        }
        return changed;
    }
}