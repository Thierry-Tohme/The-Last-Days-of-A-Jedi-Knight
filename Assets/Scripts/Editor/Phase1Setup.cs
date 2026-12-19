using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.InputSystem;
using Mode = UnityEditor.Animations.AnimatorConditionMode;
using ParamType = UnityEngine.AnimatorControllerParameterType;

/// <summary>
/// Phase 1 project setup: folders, layers, input, sprite import settings, clips and Animator Controllers.
/// Safe to re-run: existing clips and controllers are rebuilt in place, so references to them survive.
/// </summary>
public static class Phase1Setup
{
    const string Art = "Assets/jedi_assets_individual";
    const string Anim = "Assets/Animations";
    const string InputPath = "Assets/Settings/InputSystem_Actions.inputactions";
    const float PPU = 32f; // one 32px tile = one world unit

    [MenuItem("Tools/Jedi/Phase 1/Run All")]
    public static void RunAll()
    {
        SetupProject();
        ImportSprites();
        BuildAnimations();
    }

    // ------------------------------------------------------------------ Folders, layers, input

    [MenuItem("Tools/Jedi/Phase 1/1 Folders, Layers and Input")]
    public static void SetupProject()
    {
        foreach (string f in new[]
        {
            "Assets/Scripts", "Assets/Prefabs", "Assets/Scenes", "Assets/ScriptableObjects",
            Anim, Anim + "/Player", Anim + "/Droid", Anim + "/Clone", Anim + "/Vader",
            Anim + "/VFX", Anim + "/Pickups", Anim + "/Props", Anim + "/Projectiles"
        }) EnsureFolder(f);

        var tags = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
        SerializedProperty layers = tags.FindProperty("layers");
        string[] physics = { GameLayers.GroundName, GameLayers.PlayerName, GameLayers.EnemyName, GameLayers.ProjectileName };
        foreach (string name in physics) AddLayer(layers, name);
        AddSortingLayers(tags.FindProperty("m_SortingLayers"));
        tags.ApplyModifiedProperties();

        // Bodies pass through each other; melee hits use overlap queries, bolts use triggers.
        Physics2D.IgnoreLayerCollision(GameLayers.Enemy, GameLayers.Enemy, true);
        Physics2D.IgnoreLayerCollision(GameLayers.Player, GameLayers.Enemy, true);
        Physics2D.IgnoreLayerCollision(GameLayers.Projectile, GameLayers.Projectile, true);
        EditorUtility.SetDirty(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/Physics2DSettings.asset")[0]);

        SetupInput();
        AssetDatabase.SaveAssets();
        Debug.Log("[Phase1] Folders, layers and input ready.");
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }

    static void AddLayer(SerializedProperty layers, string name)
    {
        int free = -1;
        for (int i = 6; i < layers.arraySize; i++)
        {
            string current = layers.GetArrayElementAtIndex(i).stringValue;
            if (current == name) return;
            if (free < 0 && string.IsNullOrEmpty(current)) free = i;
        }
        if (free < 0) throw new InvalidOperationException("No free physics layer for " + name);
        layers.GetArrayElementAtIndex(free).stringValue = name;
    }

    static void AddSortingLayers(SerializedProperty sorting)
    {
        string[] order =
        {
            GameLayers.Sorting.Background, "Default", GameLayers.Sorting.Environment, GameLayers.Sorting.Props,
            GameLayers.Sorting.Characters, GameLayers.Sorting.Projectiles, GameLayers.Sorting.VFX, GameLayers.Sorting.Foreground
        };
        for (int target = 0; target < order.Length; target++)
        {
            int found = -1;
            for (int i = 0; i < sorting.arraySize; i++)
                if (sorting.GetArrayElementAtIndex(i).FindPropertyRelative("name").stringValue == order[target]) found = i;
            if (found < 0)
            {
                found = sorting.arraySize;
                sorting.InsertArrayElementAtIndex(found);
                SerializedProperty e = sorting.GetArrayElementAtIndex(found);
                e.FindPropertyRelative("name").stringValue = order[target];
                e.FindPropertyRelative("uniqueID").intValue = 1000 + target;
                e.FindPropertyRelative("locked").boolValue = false;
            }
            if (found != target) sorting.MoveArrayElement(found, target);
        }
    }

    static void SetupInput()
    {
        InputActionAsset asset = InputActionAsset.FromJson(File.ReadAllText(InputPath));
        InputActionMap old = asset.FindActionMap("Player");
        if (old != null && old.FindAction("Block") != null) return; // already set up

        // The template Player map binds E, C, 1 and 2 to other things, so replace it. The UI map is untouched.
        if (old != null) asset.RemoveActionMap(old);
        InputActionMap map = asset.AddActionMap("Player");

        InputAction move = map.AddAction("Move", InputActionType.Value, expectedControlLayout: "Vector2");
        AddWasd(move, "w", "s", "a", "d");
        AddWasd(move, "upArrow", "downArrow", "leftArrow", "rightArrow");
        move.AddBinding("<Gamepad>/leftStick", groups: "Gamepad");
        move.AddBinding("<Gamepad>/dpad", groups: "Gamepad");

        Button(map, "Jump", "<Keyboard>/space", "<Gamepad>/buttonSouth");
        Button(map, "Sprint", "<Keyboard>/leftShift", "<Gamepad>/leftStickPress");
        Button(map, "Crouch", "<Keyboard>/s", "<Keyboard>/downArrow", "<Gamepad>/dpad/down");
        Button(map, "Attack", "<Mouse>/leftButton", "<Keyboard>/j", "<Gamepad>/buttonWest");
        Button(map, "Block", "<Mouse>/rightButton", "<Keyboard>/k", "<Gamepad>/leftTrigger");
        Button(map, "Shoot", "<Keyboard>/e", "<Keyboard>/f", "<Gamepad>/rightTrigger");
        Button(map, "Heal", "<Keyboard>/h", "<Keyboard>/c", "<Gamepad>/buttonEast");
        Button(map, "ToggleWeapon", "<Keyboard>/q", "<Gamepad>/buttonNorth");
        Button(map, "SelectSaber", "<Keyboard>/1");
        Button(map, "SelectBlaster", "<Keyboard>/2");
        Button(map, "Pause", "<Keyboard>/escape", "<Gamepad>/start");

        File.WriteAllText(InputPath, asset.ToJson());
        UnityEngine.Object.DestroyImmediate(asset);
        AssetDatabase.ImportAsset(InputPath);
    }

    static void AddWasd(InputAction move, string up, string down, string left, string right)
    {
        const string g = "Keyboard&Mouse";
        move.AddCompositeBinding("2DVector")
            .With("Up", "<Keyboard>/" + up, g).With("Down", "<Keyboard>/" + down, g)
            .With("Left", "<Keyboard>/" + left, g).With("Right", "<Keyboard>/" + right, g);
    }

    static void Button(InputActionMap map, string name, params string[] paths)
    {
        InputAction a = map.AddAction(name, InputActionType.Button, expectedControlLayout: "Button");
        foreach (string p in paths)
            a.AddBinding(p, groups: p.StartsWith("<Gamepad>") ? "Gamepad" : "Keyboard&Mouse");
    }

    // ------------------------------------------------------------------ Sprite import

    [MenuItem("Tools/Jedi/Phase 1/2 Sprite Import Settings")]
    public static void ImportSprites()
    {
        string[] paths = AssetDatabase.FindAssets("t:Texture2D", new[] { Art })
            .Select(AssetDatabase.GUIDToAssetPath).Distinct().ToArray();
        AssetDatabase.StartAssetEditing();
        try
        {
            foreach (string path in paths) ConfigureSprite(path);
        }
        finally
        {
            AssetDatabase.StopAssetEditing();
        }
        Debug.Log("[Phase1] Configured " + paths.Length + " sprites.");
    }

    static void ConfigureSprite(string path)
    {
        var ti = (TextureImporter)AssetImporter.GetAtPath(path);
        string rel = path.Substring(Art.Length + 1);
        string name = Path.GetFileNameWithoutExtension(path);
        bool background = rel.StartsWith("backgrounds/");
        bool smoothUi = rel.StartsWith("ui/") && Regex.IsMatch(name, "^(logo|level_card|game_over|.*vignette)");

        ti.textureType = TextureImporterType.Sprite;
        ti.spriteImportMode = SpriteImportMode.Single;
        ti.spritePixelsPerUnit = PPU;
        ti.filterMode = smoothUi ? FilterMode.Bilinear : FilterMode.Point;
        ti.wrapMode = background ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
        ti.mipmapEnabled = false;
        ti.alphaIsTransparency = true;
        ti.textureCompression = TextureImporterCompression.Uncompressed;

        var s = new TextureImporterSettings();
        ti.ReadTextureSettings(s);
        s.spriteMeshType = SpriteMeshType.FullRect; // required for tiled SpriteRenderers
        s.spriteAlignment = (int)SpriteAlignment.Custom;
        s.spritePivot = PivotFor(rel, name);
        s.spriteGenerateFallbackPhysicsShape = false;
        s.spriteBorder = Regex.IsMatch(name, "^(button_|panel_frame|dialog_box)") ? Vector4.one * 12f : Vector4.zero;
        ti.SetTextureSettings(s);
        ti.SaveAndReimport();
    }

    static Vector2 PivotFor(string rel, string name)
    {
        var center = new Vector2(0.5f, 0.5f);
        var bottom = new Vector2(0.5f, 0f);
        // Feet sit a few pixels above the frame edge, so the pivot goes on the soles, not on the edge.
        if (rel.StartsWith("characters/boss_")) return new Vector2(0.5f, 4f / 96f);
        if (rel.StartsWith("characters/")) return new Vector2(0.5f, 2f / 64f);
        if (name.StartsWith("checkpoint") || name.StartsWith("force_heal")) return bottom;
        if (rel.StartsWith("props/"))
        {
            if (name.StartsWith("hanging_lamp") || name.StartsWith("banner")) return new Vector2(0.5f, 1f);
            if (name.StartsWith("pipe_") || name.StartsWith("wall_vent")) return center;
            return bottom;
        }
        return center;
    }

    // ------------------------------------------------------------------ Clips and controllers

    [MenuItem("Tools/Jedi/Phase 1/3 Clips and Animator Controllers")]
    public static void BuildAnimations()
    {
        BuildPlayer();
        BuildVader();

        const string l1 = Art + "/characters/enemies_level1_droids/security_droid_mk1_";
        const string l2 = Art + "/characters/enemies_level2_droids/security_droid_mk2_";
        const string l3 = Art + "/characters/enemies_level3_troopers/guard_trooper_";
        AnimatorController droid = BuildEnemy("Droid", "DroidMk1Melee", l1 + "melee");
        BuildOverride(droid, "Droid", "DroidMk1Melee", "DroidMk1Ranged", l1 + "ranged");
        BuildOverride(droid, "Droid", "DroidMk1Melee", "DroidMk2Melee", l2 + "melee");
        BuildOverride(droid, "Droid", "DroidMk1Melee", "DroidMk2Ranged", l2 + "ranged");
        AnimatorController clone = BuildEnemy("Clone", "CloneMelee", l3 + "melee");
        BuildOverride(clone, "Clone", "CloneMelee", "CloneRanged", l3 + "ranged");

        foreach (string d in SubFolders("effects")) BuildSimple("VFX", d, Path.GetFileName(d) == "force_choke");
        foreach (string d in SubFolders("collectibles")) BuildSimple("Pickups", d, true);
        foreach (string d in SubFolders("projectiles")) BuildSimple("Projectiles", d, true);
        foreach (string p in new[] { "flame", "hanging_lamp", "wall_turret_decor" })
            BuildSimple("Props", Art + "/props/" + p, true);

        AssetDatabase.SaveAssets();
        Debug.Log("[Phase1] Clips and Animator Controllers built.");
    }

    static IEnumerable<string> SubFolders(string category) => AssetDatabase.GetSubFolders(Art + "/" + category);

    static AnimationClip Clip(string sourceFolder, string outFolder, string clipName, float fps, bool loop)
    {
        Sprite[] frames = Directory.GetFiles(sourceFolder, "*.png")
            .Select(p => p.Replace('\\', '/'))
            .OrderBy(p => int.Parse(Regex.Match(Path.GetFileNameWithoutExtension(p), @"(\d+)$").Value))
            .Select(AssetDatabase.LoadAssetAtPath<Sprite>).ToArray();
        if (frames.Length == 0 || frames.Any(f => f == null))
            throw new InvalidOperationException("Missing sprite frames in " + sourceFolder);

        string path = Anim + "/" + outFolder + "/" + clipName + ".anim";
        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        bool isNew = clip == null;
        if (isNew) clip = new AnimationClip();
        clip.frameRate = fps;
        ObjectReferenceKeyframe[] keys = frames
            .Select((f, i) => new ObjectReferenceKeyframe { time = i / fps, value = f }).ToArray();
        AnimationUtility.SetObjectReferenceCurve(clip,
            EditorCurveBinding.PPtrCurve("", typeof(SpriteRenderer), "m_Sprite"), keys);
        AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime = loop;
        AnimationUtility.SetAnimationClipSettings(clip, settings);
        if (isNew) AssetDatabase.CreateAsset(clip, path);
        EditorUtility.SetDirty(clip);
        return clip;
    }

    static AnimatorController Controller(string path, params (string name, ParamType type)[] parameters)
    {
        var c = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
        if (c == null) c = AnimatorController.CreateAnimatorControllerAtPath(path);
        AnimatorStateMachine sm = c.layers[0].stateMachine;
        foreach (AnimatorStateTransition t in sm.anyStateTransitions) sm.RemoveAnyStateTransition(t);
        foreach (AnimatorTransition t in sm.entryTransitions) sm.RemoveEntryTransition(t);
        foreach (ChildAnimatorState s in sm.states) sm.RemoveState(s.state);
        while (c.parameters.Length > 0) c.RemoveParameter(0);
        foreach ((string name, ParamType type) p in parameters) c.AddParameter(p.name, p.type);
        return c;
    }

    static void BuildSimple(string outFolder, string source, bool loop)
    {
        string name = Pascal(Path.GetFileName(source));
        AnimationClip clip = Clip(source, outFolder, name, outFolder == "VFX" ? 15f : 12f, loop);
        AnimatorController c = Controller(Anim + "/" + outFolder + "/" + name + ".controller");
        c.layers[0].stateMachine.AddState(name).motion = clip;
        EditorUtility.SetDirty(c);
    }

    static string Pascal(string snake) =>
        string.Concat(snake.Split('_').Select(w => char.ToUpperInvariant(w[0]) + w.Substring(1)));

    // ---- State graph helpers

    struct Cond
    {
        public string Param; public Mode Mode; public float Value;
        public Cond Not() => new Cond
        {
            Param = Param, Value = Value,
            Mode = Mode == Mode.If ? Mode.IfNot : Mode == Mode.IfNot ? Mode.If : Mode == Mode.Greater ? Mode.Less : Mode.Greater
        };
        public bool Same(Cond o) => Param == o.Param && Mode == o.Mode;
    }

    static Cond On(string p) => new Cond { Param = p, Mode = Mode.If };
    static Cond Off(string p) => new Cond { Param = p, Mode = Mode.IfNot };
    static Cond Above(string p, float v) => new Cond { Param = p, Mode = Mode.Greater, Value = v };
    static Cond Below(string p, float v) => new Cond { Param = p, Mode = Mode.Less, Value = v };

    static void Instant(AnimatorStateTransition t)
    {
        t.hasExitTime = false;
        t.duration = 0f;
        t.offset = 0f;
        t.canTransitionToSelf = false;
    }

    static void ExitWhen(AnimatorState s, IEnumerable<Cond> conds)
    {
        AnimatorStateTransition t = s.AddExitTransition();
        Instant(t);
        foreach (Cond c in conds) t.AddCondition(c.Mode, c.Value, c.Param);
    }

    /// <summary>
    /// Continuous states in priority order. Entry picks the first whose conditions hold, and each state exits
    /// (back through Entry, in the same frame) once its conditions fail or a higher-priority state applies.
    /// The last one is the default state.
    /// </summary>
    static void Locomotion(AnimatorStateMachine sm, params (string name, AnimationClip clip, Cond[] conds)[] states)
    {
        for (int i = 0; i < states.Length; i++)
        {
            AnimatorState s = sm.AddState(states[i].name, new Vector3(300, i * 55));
            s.motion = states[i].clip;
            Cond[] own = states[i].conds;

            if (i == states.Length - 1) sm.defaultState = s;
            else
            {
                AnimatorTransition entry = sm.AddEntryTransition(s);
                foreach (Cond c in own) entry.AddCondition(c.Mode, c.Value, c.Param);
            }

            foreach (Cond c in own) ExitWhen(s, new[] { c.Not() });
            for (int j = 0; j < i; j++)
            {
                Cond[] higher = states[j].conds;
                if (higher.Any(h => own.Any(o => o.Not().Same(h)))) continue; // can never both apply
                ExitWhen(s, higher.Where(h => !own.Any(o => o.Same(h))));
            }
        }
    }

    /// <summary>Plays once from Any State on a trigger, then returns to whichever locomotion state applies.</summary>
    static AnimatorState OneShot(AnimatorStateMachine sm, int row, string trigger, AnimationClip clip, params Cond[] guards)
    {
        AnimatorState s = sm.AddState(trigger, new Vector3(600, row * 55));
        s.motion = clip;
        AnimatorStateTransition enter = sm.AddAnyStateTransition(s);
        Instant(enter);
        enter.canTransitionToSelf = true;
        enter.AddCondition(Mode.If, 0f, trigger);
        foreach (Cond g in guards) enter.AddCondition(g.Mode, g.Value, g.Param);
        AnimatorStateTransition done = s.AddExitTransition();
        Instant(done);
        done.hasExitTime = true; // the clip has to finish before returning
        done.exitTime = 1f;
        return s;
    }

    /// <summary>Overrides everything while a bool is set (death, being choked).</summary>
    static void Override(AnimatorStateMachine sm, int row, string state, string param, AnimationClip clip, params Cond[] guards)
    {
        AnimatorState s = sm.AddState(state, new Vector3(600, row * 55));
        s.motion = clip;
        AnimatorStateTransition enter = sm.AddAnyStateTransition(s);
        Instant(enter);
        enter.AddCondition(Mode.If, 0f, param);
        foreach (Cond g in guards) enter.AddCondition(g.Mode, g.Value, g.Param);
        ExitWhen(s, new[] { Off(param) });
    }

    // ---- Characters

    static void BuildPlayer()
    {
        const string src = Art + "/characters/player_azur_vox/";
        AnimationClip P(string folder, float fps, bool loop) => Clip(src + folder, "Player", "Azur_" + Pascal(folder), fps, loop);
        AnimatorController c = Controller(Anim + "/Player/AzurVox.controller",
            ("Speed", ParamType.Float), ("VelocityY", ParamType.Float), ("Grounded", ParamType.Bool),
            ("Sprinting", ParamType.Bool), ("Crouching", ParamType.Bool), ("Blocking", ParamType.Bool),
            ("Healing", ParamType.Bool), ("BlasterEquipped", ParamType.Bool), ("SaberOff", ParamType.Bool),
            ("Dead", ParamType.Bool), ("Choked", ParamType.Bool),
            ("Hurt", ParamType.Trigger), ("DoubleJump", ParamType.Trigger), ("Attack1", ParamType.Trigger),
            ("Attack2", ParamType.Trigger), ("Attack3", ParamType.Trigger), ("Deflect", ParamType.Trigger),
            ("Shoot", ParamType.Trigger));
        AnimatorStateMachine sm = c.layers[0].stateMachine;

        Locomotion(sm,
            ("Heal", P("heal", 12, true), new[] { On("Healing") }),
            ("Block", P("block", 12, true), new[] { On("Blocking") }),
            ("Crouch", P("crouch", 12, true), new[] { On("Grounded"), On("Crouching") }),
            ("JumpBlaster", P("jump_blaster", 12, true), new[] { Off("Grounded"), On("BlasterEquipped") }),
            ("Jump", P("jump", 12, true), new[] { Off("Grounded"), Above("VelocityY", 0.01f) }),
            ("Fall", P("fall", 12, true), new[] { Off("Grounded") }),
            ("RunBlaster", P("run_blaster", 12, true), new[] { On("Grounded"), On("BlasterEquipped"), Above("Speed", 0.1f) }),
            ("IdleBlaster", P("idle_blaster", 12, true), new[] { On("Grounded"), On("BlasterEquipped") }),
            ("Sprint", P("sprint", 15, true), new[] { On("Grounded"), On("Sprinting"), Above("Speed", 0.1f) }),
            ("Run", P("run", 12, true), new[] { On("Grounded"), Above("Speed", 0.1f) }),
            ("IdleSaberOff", P("idle_saber_off", 12, true), new[] { On("Grounded"), On("SaberOff") }),
            ("Idle", P("idle", 12, true), new[] { On("Grounded") }));

        Cond alive = Off("Dead"), free = Off("Choked");
        Override(sm, 0, "Death", "Dead", P("death", 12, false));
        Override(sm, 1, "Choked", "Choked", P("choked", 12, true), alive);
        OneShot(sm, 2, "Hurt", P("hurt", 12, false), alive, free);
        ExitWhen(OneShot(sm, 3, "DoubleJump", P("double_jump", 15, false), alive, free), new[] { On("Grounded") });
        OneShot(sm, 4, "Attack1", P("attack1", 15, false), alive, free);
        OneShot(sm, 5, "Attack2", P("attack2", 15, false), alive, free);
        OneShot(sm, 6, "Attack3", P("attack3", 15, false), alive, free);
        OneShot(sm, 7, "Deflect", P("deflect", 15, false), alive, free);
        OneShot(sm, 8, "Shoot", P("shoot", 15, false), alive, free);
        EditorUtility.SetDirty(c);
    }

    static void BuildVader()
    {
        const string src = Art + "/characters/boss_fallen_knight/";
        AnimationClip V(string folder, bool loop) => Clip(src + folder, "Vader", "Vader_" + Pascal(folder), 12, loop);
        AnimatorController c = Controller(Anim + "/Vader/Vader.controller",
            ("Speed", ParamType.Float), ("VelocityY", ParamType.Float), ("Grounded", ParamType.Bool),
            ("Blocking", ParamType.Bool), ("Choking", ParamType.Bool),
            ("Attack", ParamType.Trigger), ("ForcePush", ParamType.Trigger), ("Taunt", ParamType.Trigger));
        AnimatorStateMachine sm = c.layers[0].stateMachine;

        Locomotion(sm,
            ("Block", V("block", true), new[] { On("Blocking") }),
            ("Jump", V("jump", true), new[] { Off("Grounded"), Above("VelocityY", 0.01f) }),
            ("Fall", V("fall", true), new[] { Off("Grounded") }),
            ("Walk", V("walk", true), new[] { On("Grounded"), Above("Speed", 0.1f) }),
            ("Idle", V("idle", true), new[] { On("Grounded") }));

        Cond notChoking = Off("Choking");
        Override(sm, 0, "Choke", "Choking", V("choke", true));
        OneShot(sm, 1, "Attack", V("attack", false), notChoking);
        OneShot(sm, 2, "ForcePush", V("force_push", false), notChoking);
        OneShot(sm, 3, "Taunt", V("taunt", false), notChoking);
        EditorUtility.SetDirty(c);
    }

    static readonly (string folder, bool loop)[] EnemyClips =
        { ("idle", true), ("walk", true), ("attack", false), ("hurt", false), ("death", false) };

    static Dictionary<string, AnimationClip> EnemyClipSet(string outFolder, string prefix, string src) =>
        EnemyClips.ToDictionary(e => e.folder,
            e => Clip(src + "/" + e.folder, outFolder, prefix + "_" + Pascal(e.folder), 12, e.loop));

    static AnimatorController BuildEnemy(string name, string prefix, string src)
    {
        Dictionary<string, AnimationClip> clips = EnemyClipSet(name, prefix, src);
        AnimatorController c = Controller(Anim + "/" + name + "/" + name + ".controller",
            ("Speed", ParamType.Float), ("Dead", ParamType.Bool), ("Attack", ParamType.Trigger), ("Hurt", ParamType.Trigger));
        AnimatorStateMachine sm = c.layers[0].stateMachine;
        Locomotion(sm,
            ("Walk", clips["walk"], new[] { Above("Speed", 0.1f) }),
            ("Idle", clips["idle"], new[] { Below("Speed", 0.1f) }));
        Override(sm, 0, "Death", "Dead", clips["death"]);
        OneShot(sm, 1, "Hurt", clips["hurt"], Off("Dead"));
        OneShot(sm, 2, "Attack", clips["attack"], Off("Dead"));
        EditorUtility.SetDirty(c);
        return c;
    }

    /// <summary>Same state graph as the base enemy with another variant's clips swapped in.</summary>
    static void BuildOverride(AnimatorController baseController, string outFolder, string basePrefix, string prefix, string src)
    {
        EnemyClipSet(outFolder, prefix, src);
        string path = Anim + "/" + outFolder + "/" + prefix + ".overrideController";
        var o = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(path);
        if (o == null)
        {
            o = new AnimatorOverrideController(baseController);
            AssetDatabase.CreateAsset(o, path);
        }
        o.runtimeAnimatorController = baseController;
        var pairs = new List<KeyValuePair<AnimationClip, AnimationClip>>();
        foreach ((string folder, bool loop) e in EnemyClips)
        {
            string dir = Anim + "/" + outFolder + "/", suffix = "_" + Pascal(e.folder) + ".anim";
            pairs.Add(new KeyValuePair<AnimationClip, AnimationClip>(
                AssetDatabase.LoadAssetAtPath<AnimationClip>(dir + basePrefix + suffix),
                AssetDatabase.LoadAssetAtPath<AnimationClip>(dir + prefix + suffix)));
        }
        o.ApplyOverrides(pairs);
        EditorUtility.SetDirty(o);
    }
}
