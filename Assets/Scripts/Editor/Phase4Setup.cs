using System;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static Phase2Setup;
using Object = UnityEngine.Object;

/// <summary>Builds the level UI, door, exit and barrier prefabs, the four levels, the menus and Build Settings.</summary>
public static class Phase4Setup
{
    const string Scenes = "Assets/Scenes/";
    const string M1 = "DroidMk1Melee", R1 = "DroidMk1Ranged", M2 = "DroidMk2Melee", R2 = "DroidMk2Ranged", CM = "CloneMelee", CR = "CloneRanged";

    static readonly Vector2 Centre = new Vector2(0.5f, 0.5f), Top = new Vector2(0.5f, 1f), TopLeft = new Vector2(0f, 1f);
    static readonly Color Gold = new Color(1f, 0.82f, 0.5f), Pale = new Color(0.62f, 0.8f, 0.95f);

    static Transform _geometry, _props;

    [MenuItem("Tools/Jedi/Phase 4/Run All (rebuilds every level)")]
    public static void RunAll()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        BuildPhase4Prefabs();
        BuildLevel1();
        BuildLevel2();
        BuildLevel3();
        BuildLevel4();
        BuildEnding();
        BuildMainMenu();
        SetBuildSettings();
    }

    [MenuItem("Tools/Jedi/Phase 4/Build Settings")]
    public static void SetBuildSettings()
    {
        string[] names = new[] { SceneFlow.MainMenu }.Concat(SceneFlow.Levels).Concat(new[] { SceneFlow.Ending }).ToArray();
        EditorBuildSettings.scenes = names.Select(n => new EditorBuildSettingsScene(Scenes + n + ".unity", true)).ToArray();
        PlayerSettings.productName = "The Last Days of a Jedi Knight";
        AssetDatabase.SaveAssets();
        Debug.Log("[Phase4] Build Settings: " + string.Join(", ", names));
    }

    // ------------------------------------------------------------------ Prefabs

    [MenuItem("Tools/Jedi/Phase 4/Prefabs")]
    public static void BuildPhase4Prefabs()
    {
        BuildDoor();
        BuildBarrier();
        BuildExit();
        BuildLevelUi();
        OutlineHud();
        BuildEntranceVfx();
        Phase3Setup.BuildSoundLibrary();
        AssetDatabase.SaveAssets();
    }

    /// <summary>Particles for the two entrances in Level 4.</summary>
    [MenuItem("Tools/Jedi/Phase 4/Entrance effects")]
    public static void BuildEntranceVfx()
    {
        Color red = new Color(1f, 0.2f, 0.15f), blue = new Color(0.45f, 0.8f, 1f);
        // Negative speed: the motes stream in from a ring towards the centre.
        Phase3Setup.Burst("ForceGather", "heal_sparkle/heal_sparkle_00", 18, 0.35f, 0.5f, -6f, -4f, 0.4f, 0.9f, 0f, blue);
        Phase3Setup.Burst("DarkGather", "spark/spark_00", 12, 0.35f, 0.5f, -6f, -4f, 0.15f, 0.4f, 0f, red);
        foreach (string gather in new[] { "ForceGather", "DarkGather" })
            Phase3Setup.Patch("VFX/" + gather, root =>
            {
                ParticleSystem.ShapeModule shape = root.GetComponent<ParticleSystem>().shape;
                shape.radius = 2.4f;
                shape.radiusThickness = 0.3f;
            });
        Phase3Setup.Burst("DarkSmoke", "smoke_puff/smoke_puff_03", 5, 0.7f, 1.3f, 0.3f, 1.1f, 0.6f, 1.4f, -0.12f, new Color(0.12f, 0.05f, 0.07f, 0.85f), spin: true);
        Phase3Setup.Burst("ForceBlast", "heal_sparkle/heal_sparkle_00", 50, 0.4f, 1f, 4f, 12f, 0.4f, 0.9f, 0.8f, blue);
        Phase3Setup.Burst("DarkBlast", "spark/spark_00", 50, 0.4f, 1f, 5f, 14f, 0.2f, 0.5f, 0.8f, red);
    }

    static void SetEntrance(Entrance e, string gather, string blast, Color ring)
    {
        Set(e, "hallLight", Object.FindFirstObjectByType<Light2D>());
        Set(e, "gatherVfx", Vfx(gather));
        Set(e, "blastVfx", Vfx(blast));
        Set(e, "dustVfx", Vfx("DustPuff"));
        Set(e, "ringVfx", Vfx("DoubleJumpRing"));
        var so = new SerializedObject(e);
        so.FindProperty("ringColor").colorValue = ring;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static void BuildDoor()
    {
        var go = new GameObject("BaseDoor");
        var r = go.AddComponent<SpriteRenderer>();
        r.sprite = Load<Sprite>(Art + "props/base_door/base_door_00.png");
        r.sortingLayerName = GameLayers.Sorting.Props;
        Phase3Setup.Trigger(go, new Vector2(0f, 1.5f), new Vector2(5f, 3f));
        var solid = new GameObject("Solid") { layer = GameLayers.Ground };
        solid.transform.SetParent(go.transform, false);
        var box = solid.AddComponent<BoxCollider2D>();
        box.offset = new Vector2(0f, 1.5f);
        box.size = new Vector2(1.6f, 3f);
        var door = go.AddComponent<BaseDoor>();
        Set(door, "solid", box);
        Set(door, "sprite", r);
        Set(door, "openSprite", Load<Sprite>(Art + "props/base_door/base_door_01.png"));
        Save(go, "World/BaseDoor");
    }

    static void BuildBarrier()
    {
        var go = new GameObject("EnergyBarrier") { layer = GameLayers.Ground };
        var box = go.AddComponent<BoxCollider2D>();
        box.offset = new Vector2(0f, 10f);
        box.size = new Vector2(0.4f, 20f);
        Beam(go.transform, "Glow", new Color(1f, 0.2f, 0.15f, 0.35f), 0.5f, 20f);
        Beam(go.transform, "Core", new Color(1f, 0.75f, 0.7f, 0.8f), 0.12f, 20f);
        Save(go, "World/EnergyBarrier");
    }

    static void BuildExit()
    {
        var go = new GameObject("LevelExit");
        Phase3Setup.Trigger(go, new Vector2(0f, 2f), new Vector2(1.6f, 4f));
        var marker = new GameObject("Marker");
        marker.transform.SetParent(go.transform, false);
        Beam(marker.transform, "Glow", new Color(0.3f, 1f, 0.7f, 0.25f), 1.6f, 12f);
        Beam(marker.transform, "Core", new Color(0.7f, 1f, 0.9f, 0.35f), 0.7f, 12f);
        marker.SetActive(false);
        Set(go.AddComponent<LevelExit>(), "marker", marker);
        Save(go, "World/LevelExit");
    }

    static void Beam(Transform parent, string name, Color color, float width, float height)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = new Vector3(0f, height * 0.5f, 0f);
        Vector3 size = WhiteSprite().bounds.size;
        go.transform.localScale = new Vector3(width / size.x, height / size.y, 1f);
        var r = go.AddComponent<SpriteRenderer>();
        r.sprite = WhiteSprite();
        r.color = color;
        r.sortingLayerName = GameLayers.Sorting.Props;
        r.sortingOrder = 5;
    }

    // ------------------------------------------------------------------ UI

    static GameObject NewCanvas(string name, int order)
    {
        var go = new GameObject(name, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster)) { layer = LayerMask.NameToLayer("UI") };
        go.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        go.GetComponent<Canvas>().sortingOrder = order;
        var scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(640f, 360f);
        scaler.matchWidthOrHeight = 0.5f;
        scaler.referencePixelsPerUnit = 32f;
        return go;
    }

    static Image Cover(Transform parent, string name, Color color)
    {
        Image i = Img(parent, name, null, Vector2.zero, Vector2.zero, Vector2.zero);
        i.rectTransform.anchorMax = Vector2.one;
        i.sprite = WhiteSprite();
        i.color = color;
        return i;
    }

    static TMP_Text Text(Transform parent, string name, string text, Vector2 anchor, Vector2 position, Vector2 size, float fontSize, Color color,
        TextAlignmentOptions align = TextAlignmentOptions.Center, bool wrap = false)
    {
        TMP_Text t = Label(parent, name, anchor, position, size, align, fontSize);
        t.text = text;
        t.color = color;
        if (wrap) t.textWrappingMode = TextWrappingModes.Normal;
        return t;
    }

    static Button MakeButton(Transform parent, string text, Vector2 position)
    {
        Image image = Img(parent, text + "Button", "ui/button_normal.png", Centre, position, new Vector2(160f, 32f));
        image.raycastTarget = true;
        var b = image.gameObject.AddComponent<Button>();
        b.transition = Selectable.Transition.SpriteSwap;
        var hover = Load<Sprite>(Art + "ui/button_hover.png");
        b.spriteState = new SpriteState
        {
            highlightedSprite = hover, selectedSprite = hover,
            pressedSprite = Load<Sprite>(Art + "ui/button_pressed.png"), disabledSprite = Load<Sprite>(Art + "ui/button_pressed.png")
        };
        TMP_Text label = Text(image.transform, "Label", text.ToUpperInvariant(), Centre, Vector2.zero, new Vector2(142f, 28f), 12f, Color.white);
        label.enableAutoSizing = true; // long labels shrink to fit
        label.fontSizeMin = 8f;
        label.fontSizeMax = 12f;
        return b;
    }

    static void MakeSoundToggle(Transform parent, Vector2 anchor, Vector2 position)
    {
        Image image = Img(parent, "SoundToggle", "ui/icon_sound_on.png", anchor, position, new Vector2(32f, 32f));
        image.raycastTarget = true;
        image.gameObject.AddComponent<Button>();
        var toggle = image.gameObject.AddComponent<SoundToggle>();
        Set(toggle, "onIcon", Load<Sprite>(Art + "ui/icon_sound_on.png"));
        Set(toggle, "offIcon", Load<Sprite>(Art + "ui/icon_sound_off.png"));
    }

    static void BuildLevelUi()
    {
        GameObject go = NewCanvas("LevelUI", 20);
        Transform root = go.transform;
        var ui = go.AddComponent<LevelUI>();

        var shade = new Color(0.03f, 0.03f, 0.08f, 0.8f);
        Image objectiveBack = Img(root, "ObjectiveBack", null, TopLeft, new Vector2(4f, -94f), new Vector2(100f, 20f));
        Image hintBack = Img(root, "HintBack", null, Top, new Vector2(0f, -124f), new Vector2(100f, 20f));
        hintBack.rectTransform.pivot = Centre;
        foreach (Image back in new[] { objectiveBack, hintBack })
        {
            back.sprite = WhiteSprite();
            back.color = shade;
        }
        Set(ui, "objectiveBack", objectiveBack);
        Set(ui, "hintBack", hintBack);
        Set(ui, "objectiveText", Text(root, "Objective", "", TopLeft, new Vector2(10f, -98f), new Vector2(230f, 30f), 9f, Gold, TextAlignmentOptions.TopLeft, true));
        Set(ui, "hintText", Text(root, "Hint", "", Top, new Vector2(0f, -104f), new Vector2(460f, 40f), 13f, Gold, TextAlignmentOptions.Center, true));

        Image box = Img(root, "Dialogue", "ui/dialog_box.png", Top, new Vector2(0f, -100f), new Vector2(440f, 78f));
        Set(ui, "dialogueBox", box.gameObject);
        Set(ui, "speakerText", Text(box.transform, "Speaker", "", TopLeft, new Vector2(14f, -8f), new Vector2(300f, 16f), 11f, Gold, TextAlignmentOptions.MidlineLeft));
        Set(ui, "dialogueText", Text(box.transform, "Line", "", TopLeft, new Vector2(14f, -25f), new Vector2(412f, 46f), 11f, Color.white, TextAlignmentOptions.TopLeft, true));
        Set(ui, "skipPrompt", Text(box.transform, "Continue", "SPACE / CLICK", new Vector2(1f, 0f), new Vector2(-10f, 4f), new Vector2(100f, 10f), 7f, Pale, TextAlignmentOptions.MidlineRight).gameObject);

        GameObject gameOver = Cover(root, "GameOver", new Color(0f, 0f, 0f, 0.8f)).gameObject;
        Img(gameOver.transform, "Title", "ui/game_over.png", Centre, new Vector2(0f, 62f), new Vector2(525f, 140f));
        Button retry = MakeButton(gameOver.transform, "Retry from checkpoint", new Vector2(0f, 0f));
        Button restart1 = MakeButton(gameOver.transform, "Restart level", new Vector2(0f, -38f));
        Button menu1 = MakeButton(gameOver.transform, "Main menu", new Vector2(0f, -76f));

        GameObject pause = Cover(root, "Pause", new Color(0f, 0f, 0f, 0.6f)).gameObject;
        Img(pause.transform, "Panel", "ui/panel_frame.png", Centre, Vector2.zero, new Vector2(256f, 200f));
        Text(pause.transform, "Title", "PAUSED", Centre, new Vector2(0f, 72f), new Vector2(200f, 24f), 18f, Gold);
        Button resume = MakeButton(pause.transform, "Resume", new Vector2(0f, 34f));
        Button restart2 = MakeButton(pause.transform, "Restart level", new Vector2(0f, -4f));
        Button menu2 = MakeButton(pause.transform, "Main menu", new Vector2(0f, -42f));
        MakeSoundToggle(pause.transform, Centre, new Vector2(0f, -78f));

        Set(ui, "fade", Cover(root, "Fade", Color.black));
        Set(ui, "card", Img(root, "Card", null, Centre, new Vector2(0f, -20f), new Vector2(525f, 180f)));
        Set(ui, "pausePanel", pause);
        Set(ui, "gameOverPanel", gameOver);
        Set(ui, "resumeButton", resume);
        Set(ui, "retryButton", retry);
        SetArray(ui, "restartButtons", restart1, restart2);
        SetArray(ui, "menuButtons", menu1, menu2);
        OutlineText(go.transform.Find("Objective"));
        OutlineText(go.transform.Find("Hint"));
        Save(go, "UI/LevelUI");
    }

    /// <summary>Dark edge on every label below the given object, so light text stays readable over the sun and planets.</summary>
    static void OutlineText(Transform root)
    {
        const string path = Prefabs + "Materials/TextOutline.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        foreach (TMP_Text t in root.GetComponentsInChildren<TMP_Text>(true))
        {
            if (material == null)
            {
                material = new Material(t.font.material);
                material.EnableKeyword("OUTLINE_ON");
                material.SetFloat("_FaceDilate", 0.2f);
                material.SetFloat("_OutlineWidth", 0.25f);
                material.SetColor("_OutlineColor", new Color(0.03f, 0.03f, 0.08f, 1f));
                AssetDatabase.CreateAsset(material, path);
            }
            t.fontSharedMaterial = material;
        }
    }

    static void OutlineHud()
    {
        const string path = Prefabs + "UI/HUD.prefab";
        GameObject hud = PrefabUtility.LoadPrefabContents(path);
        OutlineText(hud.transform);
        PrefabUtility.SaveAsPrefabAsset(hud, path);
        PrefabUtility.UnloadPrefabContents(hud);
    }

    // ------------------------------------------------------------------ Level pieces

    static void NewLevel(string tiles, string background, float length, bool blaster, bool doubleJump, int chips)
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        TileSet = tiles;
        LevelLength = length;
        MakeLight();
        var level = new GameObject("LevelSettings").AddComponent<LevelSettings>();
        Set(level, "blasterUnlocked", blaster);
        Set(level, "doubleJumpUnlocked", doubleJump);
        Set(level, "memoryChipsRequired", chips);
        Scenery(background);
        _geometry = new GameObject("Geometry").transform;
        _props = new GameObject("Props").transform;
        Block(_geometry, "WallLeft", -1, 0, 1, 22);
        Block(_geometry, "WallRight", length, 0, 1, 22);
        GameObject kill = Place("World/KillZone", new Vector3(length * 0.5f, -4f, 0f));
        kill.GetComponent<BoxCollider2D>().size = new Vector2(length + 10f, 2f);
    }

    static void MakeLight()
    {
        var light = new GameObject("Global Light 2D").AddComponent<Light2D>();
        light.lightType = Light2D.LightType.Global;
        LightAllSortingLayers(light);
    }

    static void Scenery(string background)
    {
        string bg = Art + "backgrounds/" + background + "/" + background + "_";
        Layer("Sky", bg + "sky.png", 0, 0.97f, true);
        Layer("Far", bg + "far.png", 1, 0.85f, false);
        Layer("Mid", bg + "mid.png", 2, 0.65f, false);
    }

    static void Layer(string name, string sprite, int order, float follow, bool vertical)
    {
        var go = new GameObject("Background_" + name);
        go.transform.position = new Vector3(10f, 5.625f, 0f);
        SpriteRenderer r = TiledSprite(go, sprite, new Vector2(80f, 11.25f), GameLayers.Sorting.Background, order);
        if (vertical) r.transform.localScale = Vector3.one * 1.02f; // no hairline at the screen edge
        var p = go.AddComponent<Parallax>();
        Set(p, "follow", follow);
        Set(p, "followVertically", vertical);
        Set(p, "repeatWidth", vertical ? 20.4f : 20f);
    }

    static SpriteRenderer TiledSprite(GameObject go, string sprite, Vector2 size, string layer, int order)
    {
        var r = go.AddComponent<SpriteRenderer>();
        r.sprite = Load<Sprite>(sprite);
        r.drawMode = SpriteDrawMode.Tiled;
        r.size = size;
        r.sortingLayerName = layer;
        r.sortingOrder = order;
        return r;
    }

    static void Ground(float from, float to) => Block(_geometry, "Ground_" + from, from, 0, to - from, 2);

    /// <summary>Thin floating platform; y is the height of its top surface.</summary>
    static void Platform(float x, float top, int width)
    {
        var go = new GameObject("Platform_" + x) { layer = GameLayers.Ground };
        go.transform.SetParent(_geometry);
        go.transform.position = new Vector3(x + width * 0.5f, top - 0.5f, 0f);
        var box = go.AddComponent<BoxCollider2D>();
        box.size = new Vector2(width, 0.5f);
        box.offset = new Vector2(0f, 0.25f);
        Tiled(go.transform, "Art", "platform_mid", 0f, new Vector2(width, 1f));
    }

    static SpriteRenderer Prop(string name, float x, float y = 2f, int order = 0, float scale = 1f, string controller = null)
    {
        var go = new GameObject(name);
        go.transform.SetParent(_props);
        go.transform.position = new Vector3(x, y, 0f);
        go.transform.localScale = Vector3.one * scale;
        if (controller != null) AddAnimatedSprite(go, Anim + controller, GameLayers.Sorting.Props, order);
        else
        {
            go.AddComponent<SpriteRenderer>();
            go.GetComponent<SpriteRenderer>().sortingLayerName = GameLayers.Sorting.Props;
            go.GetComponent<SpriteRenderer>().sortingOrder = order;
        }
        var r = go.GetComponent<SpriteRenderer>();
        if (controller == null || controller.StartsWith("Props/")) r.sprite = Load<Sprite>(Art + "props/" + name + "/" + name + "_00.png");
        return r;
    }

    static void Props(string name, params float[] xs)
    {
        foreach (float x in xs) Prop(name, x);
    }

    static void Flames(params float[] xs)
    {
        foreach (float x in xs) Prop("flame", x, 2f, 1, 1f, "Props/Flame.controller");
    }

    /// <summary>
    /// Plays only the idle clip. The gameplay controller needs PlayerController to drive it; on its own it thinks
    /// Azur is in the air and flickers through the falling frames.
    /// </summary>
    internal static string MenuIdleController()
    {
        const string path = "Player/AzurMenuIdle.controller";
        if (AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(Anim + path) == null)
        {
            var c = UnityEditor.Animations.AnimatorController.CreateAnimatorControllerAtPath(Anim + path);
            UnityEditor.Animations.AnimatorState idle = c.layers[0].stateMachine.AddState("Idle");
            idle.motion = Load<AnimationClip>(Anim + "Player/Azur_Idle.anim");
            idle.speed = 0.5f; // a calm breath rather than a combat stance
            AssetDatabase.SaveAssets();
        }
        return path;
    }

    static EnemyBase Spawn(string prefab, float x, float y = 2f) => Place("Enemies/" + prefab, new Vector3(x, y, 0f)).GetComponent<EnemyBase>();

    static void Orbs(params float[] xs)
    {
        foreach (float x in xs) Place("World/ForceOrb", new Vector3(x, 2.7f, 0f));
    }

    /// <summary>Keep other props and pickups at least 0.2 units clear of these; the Phase 4 play test checks it.</summary>
    static void Checkpoints(params float[] xs)
    {
        foreach (float x in xs) Place("World/Checkpoint", new Vector3(x, 2f, 0f));
    }

    static void SpikeRow(float from, int count)
    {
        for (int i = 0; i < count; i++)
        {
            GameObject s = Place("World/Spikes", new Vector3(from + i + 0.5f, 2.5f, 0f));
            s.GetComponent<SpriteRenderer>().sprite = Load<Sprite>(Art + "tiles/" + TileSet + "/spikes.png");
        }
    }

    static void Hint(float x, string message, float y = 2f)
    {
        var go = new GameObject("Hint_" + x);
        go.transform.position = new Vector3(x, y, 0f);
        Phase3Setup.Trigger(go, new Vector2(0f, 4f), new Vector2(2f, 8f));
        SetString(go.AddComponent<HintTrigger>(), "message", message);
    }

    /// <summary>An ambush: waves[i] is a list of (prefab, x). Later waves drop in from above the screen.</summary>
    static EnemyWave Ambush(string name, float triggerX, float barrierX, string hint, params (string prefab, float x)[][] waves)
    {
        var go = new GameObject(name);
        go.transform.position = new Vector3(triggerX, 2f, 0f);
        Phase3Setup.Trigger(go, new Vector2(0f, 6f), new Vector2(1f, 14f));
        var wave = go.AddComponent<EnemyWave>();
        SetString(wave, "startHint", hint);
        if (barrierX > 0f) Set(wave, "barrier", Place("World/EnergyBarrier", new Vector3(barrierX, 2f, 0f)));
        for (int i = 0; i < waves.Length; i++)
        {
            var group = new GameObject("Wave" + (i + 1)).transform;
            group.SetParent(go.transform, false);
            foreach ((string prefab, float x) in waves[i])
            {
                EnemyBase e = Spawn(prefab, x, i == 0 ? 2f : 13.5f);
                e.transform.SetParent(group, true);
                e.gameObject.SetActive(false);
            }
        }
        return wave;
    }

    static (string, float)[] Wave(params (string, float)[] enemies) => enemies;

    static LevelExit Exit(float x, string ship, float shipX, string lockedHint, EnemyWave requiredWave = null)
    {
        var exit = Place("World/LevelExit", new Vector3(x, 2f, 0f)).GetComponent<LevelExit>();
        SetString(exit, "lockedHint", lockedHint);
        if (ship != null) SetExtraction(exit, Prop(ship, shipX, 2.1f, 6).transform, requiredWave);
        return exit;
    }

    /// <summary>The ship stays away until the objective is done, then flies in to collect Azur.</summary>
    public static void SetExtraction(LevelExit exit, Transform ship, EnemyWave requiredWave)
    {
        var arrival = ship.gameObject.AddComponent<ShipArrival>();
        Set(arrival, "dustVfx", Vfx("DustPuff"));
        Set(arrival, "smokeVfx", Vfx("Smoke"));
        var so = new SerializedObject(arrival);
        so.FindProperty("fromScreenEdge").boolValue = true;
        so.FindProperty("flightTime").floatValue = 3.2f;
        so.ApplyModifiedPropertiesWithoutUndo();
        Set(exit, "ship", ship);
        if (requiredWave != null) Set(exit, "requiredWave", requiredWave);
    }

    /// <summary>Player, camera, HUD, LevelUI and LevelFlow, then saves the scene.</summary>
    static LevelFlow Finish(string scene, float playerX, int card, LevelFlow.Goal goal, (string, string)[] intro, (string, string)[] outro)
    {
        GameObject player = Place("Player/Player", new Vector3(playerX, 2f, 0f));
        var follow = Place("Core/GameCamera", new Vector3(10f, 5.6f, -10f)).GetComponent<CameraFollow2D>();
        Set(follow, "target", player.transform);
        Set(follow, "minBounds", Vector2.zero);
        Set(follow, "maxBounds", new Vector2(LevelLength, 14f));
        Place("UI/HUD", Vector3.zero);
        var ui = Place("UI/LevelUI", Vector3.zero).GetComponent<LevelUI>();
        Image cardImage = ui.transform.Find("Card").GetComponent<Image>();
        cardImage.sprite = Load<Sprite>(Art + "ui/level_card_" + card + ".png");
        PrefabUtility.RecordPrefabInstancePropertyModifications(cardImage);
        var flow = new GameObject("LevelFlow").AddComponent<LevelFlow>();
        Set(flow, "goal", (int)goal);
        Set(flow, "ui", ui);
        SetLines(flow, "intro", intro);
        SetLines(flow, "outro", outro);
        SaveScene(scene);
        return flow;
    }

    static void SaveScene(string scene) => EditorSceneManager.SaveScene(SceneManager.GetActiveScene(), Scenes + scene + ".unity");

    static void SetString(Object target, string field, string value)
    {
        var so = new SerializedObject(target);
        so.FindProperty(field).stringValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static void SetArray(Object target, string field, params Object[] values)
    {
        var so = new SerializedObject(target);
        SerializedProperty p = so.FindProperty(field);
        p.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static void SetLines(Object target, string field, (string speaker, string text)[] lines)
    {
        var so = new SerializedObject(target);
        SerializedProperty p = so.FindProperty(field);
        p.arraySize = lines.Length;
        for (int i = 0; i < lines.Length; i++) SetLine(p.GetArrayElementAtIndex(i), lines[i]);
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static void SetLine(SerializedProperty p, (string speaker, string text) line)
    {
        p.FindPropertyRelative("speaker").stringValue = line.speaker;
        p.FindPropertyRelative("text").stringValue = line.text;
    }

    // ------------------------------------------------------------------ Level 1

    [MenuItem("Tools/Jedi/Phase 4/Level 1")]
    public static void BuildLevel1()
    {
        NewLevel("l1_alien_landing", "l1_alien_landing", 126f, false, false, 6);
        Ground(0, 36);
        Ground(39, 72);
        Ground(76, 126);
        Platform(53, 4.5f, 4);
        Platform(95, 4.5f, 5);

        // Landing zone
        Prop("landing_pad_plate", 6f, 1.95f, -1);
        var arrival = Prop("jedi_cruiser", 6f, 2.1f, -2).gameObject.AddComponent<ShipArrival>();
        Set(arrival, "dustVfx", Load<GameObject>("Assets/Prefabs/VFX/DustPuff.prefab"));
        Set(arrival, "smokeVfx", Load<GameObject>("Assets/Prefabs/VFX/Smoke.prefab"));
        Prop("field_tent", 14.5f, 2f, -1, 1.5f);
        Props("alien_tree", 19, 32.2f, 46, 66, 80, 113.5f);
        Props("alien_bush", 18, 30.5f, 50, 78, 87, 111);
        Props("alien_mushroom", 22, 47, 60, 89, 101);
        Props("alien_plant", 25, 43, 64, 83, 108);
        Props("rock_big", 29, 68, 92);
        Props("wreck", 41, 58, 99);
        Props("crate_stack", 62, 106);

        Spawn(M1, 24); Spawn(M1, 31);
        Spawn(R1, 48); Spawn(M1, 57); Spawn(M1, 64);
        Spawn(M1, 85); Spawn(R1, 93); Spawn(M1, 100); Spawn(R1, 109);
        Orbs(27, 55, 82, 97.5f);
        Place("World/ForceOrb", new Vector3(55f, 5.2f, 0f));
        Checkpoints(34.5f, 70.5f, 103); // before each pit, then mid-way

        Hint(6, "A / D to move   SHIFT to sprint   SPACE to jump");
        Hint(18, "LEFT CLICK or J: lightsaber. Tap three times for a combo");
        Hint(33.5f, "Jump the pit. Falling costs health");
        Hint(42, "Hold RIGHT CLICK or K to block and send blaster bolts back. It uses the Force");
        Hint(67, "Hold H or C to meditate: turns Force into health, but leaves you open");

        Prop("landing_pad_plate", 119f, 1.95f, -1);
        Exit(118.5f, "jedi_cruiser", 119f, "OBJECTIVE NOT COMPLETE");
        LevelFlow flow = Finish("Level1_HelpArrived", 8f, 1, LevelFlow.Goal.ClearAndCollect, new[]
        {
            ("CLONE COMMANDER", "General Vox! Your timing is perfect. The droids have us pinned at the landing zone."),
            ("AZUR VOX", "Hold this position, Commander. I will break their line."),
            ("CLONE COMMANDER", "Their memory chips should show us where the base is. Bring back at least six, sir.")
        }, new[] { ("AZUR VOX", "The chips point to a base beyond the ridge. Take us there.") });
        Set(flow, "arrival", arrival);
        SaveScene("Level1_HelpArrived");
    }

    // ------------------------------------------------------------------ Level 2

    [MenuItem("Tools/Jedi/Phase 4/Level 2")]
    public static void BuildLevel2()
    {
        const float gateX = 101f, end = 146f;
        NewLevel("l2_enemy_base", "l2_enemy_exterior", end, true, false, 7);
        Ground(0, 28);
        Ground(31, 60);
        Ground(64, end);
        Block(_geometry, "Step", 44, 2, 5, 2);
        Platform(50, 5.5f, 5);
        Platform(80, 4.5f, 5);

        // Base: solid wall above the gate, then a roofed interior.
        Block(_geometry, "GateWall", gateX - 1f, 5, 2, 17);
        Block(_geometry, "Ceiling", gateX + 1f, 10, end - gateX - 1f, 12);
        Interior("l2_base_interior_wall", gateX, end, 3);
        Interior("l2_base_interior_pipes", gateX, end, 4);
        var gate = Place("World/BaseDoor", new Vector3(gateX, 2f, 0f)).GetComponent<BaseDoor>();

        Props("crate_stack", 12, 40, 70, 91, 108, 131);
        Props("explosive_barrel", 14, 38, 52, 88, 110);
        Props("metal_railing", 5, 7, 33, 35, 66, 68, 93, 97);
        Props("warning_sign", 27.4f, 58.5f, 98.5f);
        Props("rock_small", 18, 54, 75);
        Props("wreck", 22, 85);
        Props("console", 116, 118, 137);
        foreach (float x in new[] { 106f, 114f, 122f, 130f }) Prop("hanging_lamp", x, 10f, 0, 1f, "Props/HangingLamp.controller");
        foreach (float x in new[] { 111f, 127f }) Prop("wall_vent", x, 7.5f, -1);
        Prop("wall_turret_decor", 99.4f, 8f, 0, 1f, "Props/WallTurretDecor.controller");

        Spawn(M1, 18); Spawn(R1, 24);
        Spawn(M2, 39); Spawn(R1, 46.5f, 4f); Spawn(M1, 55);
        Spawn(R2, 70); Spawn(M2, 76); Spawn(R1, 82.5f, 4.5f); Spawn(M2, 90);
        EnemyBase[] room = { Spawn(M2, 112), Spawn(R2, 117), Spawn(M2, 124), Spawn(R2, 130), Spawn(M2, 134) };

        Orbs(21, 36, 73, 87, 115, 127);
        Place("World/ForceOrb", new Vector3(52.5f, 6.2f, 0f));
        Place("World/SaberBoost", new Vector3(67f, 2.7f, 0f));
        Place("World/SaberBoost", new Vector3(106f, 2.7f, 0f));
        Checkpoints(26, 57, 95, 104);
        Hint(7, "BLASTER UNLOCKED. Press E or F to fire, Q to keep it drawn");
        Hint(67, "LIGHTSABER BOOST: stronger strikes for 12 seconds");

        Prop("console", 141f, 2f, 1, 1.5f);
        Exit(141f, null, 0f, "CLEAR THE COMMAND ROOM FIRST");
        LevelFlow flow = Finish("Level2_CounterAttack", 4f, 2, LevelFlow.Goal.BaseAssault, new[]
        {
            ("CLONE COMMANDER", "The base is dead ahead, General. The gate is sealed with a security code."),
            ("AZUR VOX", "Their memory chips will give it to us. Have your men cover the perimeter."),
            ("CLONE COMMANDER", "Take this blaster, sir. These newer droids won't line up for your saber.")
        }, new[]
        {
            ("AZUR VOX", "The base is ours. Commander, send the signal to the fleet."),
            ("CLONE COMMANDER", "...Stand by, General. We are receiving new orders.")
        });
        Set(flow, "gate", gate);
        SetArray(flow, "commandRoom", room);
        SaveScene("Level2_CounterAttack");
    }

    static void Interior(string sprite, float from, float to, int order)
    {
        var go = new GameObject("Interior_" + order);
        go.transform.position = new Vector3((from + to) * 0.5f, 5.625f, 0f);
        TiledSprite(go, Art + "backgrounds/l2_base_interior/" + sprite + ".png", new Vector2(to - from, 11.25f), GameLayers.Sorting.Background, order);
    }

    // ------------------------------------------------------------------ Level 3

    [MenuItem("Tools/Jedi/Phase 4/Level 3")]
    public static void BuildLevel3()
    {
        NewLevel("l3_burning_battlefield", "l3_order66", 190f, true, true, 0);
        Ground(0, 28);
        Ground(37.5f, 66); // 9.5 wide: too far for a sprinting single jump
        Platform(73, 4f, 4);
        Ground(84, 112);
        Block(_geometry, "Cliff", 100, 2, 12, 4); // 4 high: needs a double jump
        Ground(122.5f, 160);
        Ground(170, 190);

        Props("wreck", 13, 45, 92, 130, 150);
        Props("rock_big", 21.2f, 60, 96, 143.68f);
        Props("rock_small", 9, 52, 126, 153.5f);
        Props("crate_stack", 48, 88, 147);
        Props("explosive_barrel", 57, 137);
        Flames(12.4f, 25.5f, 44.2f, 60.8f, 91.3f, 129.2f, 140.6f, 151f, 174f);

        Ambush("Ambush_Betrayal", 9, 26.5f, "THE CLONES HAVE TURNED ON YOU", Wave((CM, 17), (CR, 22)));
        Ambush("Ambush_Ruins", 43, 64.5f, "", Wave((CM, 51), (CR, 58)), Wave((CM, 48), (CM, 56)));
        Spawn(CM, 94);
        Spawn(CR, 107, 6f);
        Ambush("Ambush_Ridge", 128, 158.5f, "", Wave((CM, 136), (CR, 144)), Wave((CM, 132), (CR, 148), (CM, 152)));
        EnemyWave last = Ambush("Ambush_Starfighter", 173, 182.5f, "REACH YOUR STARFIGHTER", Wave((CM, 178), (CR, 180.5f)));
        SpikeRow(54, 2);
        SpikeRow(139, 3);

        Orbs(6, 20, 39, 58.3f, 86.5f, 125.5f, 146, 157, 172.6f);
        Place("World/ForceOrb", new Vector3(75f, 4.7f, 0f));
        Place("World/ForceOrb", new Vector3(110f, 6.7f, 0f));
        Place("World/SaberBoost", new Vector3(42f, 2.7f, 0f));
        Place("World/SaberBoost", new Vector3(127f, 2.7f, 0f));
        Checkpoints(23.5f, 40.5f, 63, 85, 124, 155.5f, 171);
        Place("World/Checkpoint", new Vector3(104f, 6f, 0f));
        Hint(26, "DOUBLE JUMP: press SPACE again in mid-air. Sprint first to cross wide gaps");

        Prop("landing_pad_plate", 186f, 1.95f, -1);
        Exit(185.5f, "jedi_cruiser", 186f, "", last);
        Finish("Level3_Order66", 4f, 3, LevelFlow.Goal.Escape, new[]
        {
            ("TRANSMISSION", "Execute Order 66."),
            ("CLONE COMMANDER", "It will be done, my lord."),
            ("AZUR VOX", "I sense... so many voices, gone at once. Commander, lower your weapons!")
        }, new[] { ("AZUR VOX", "The Temple is calling for help. I have to go back.") });
    }

    // ------------------------------------------------------------------ Level 4

    [MenuItem("Tools/Jedi/Phase 4/Level 4")]
    public static void BuildLevel4()
    {
        NewLevel("l4_jedi_temple", "l4_jedi_temple", 46f, true, true, 0);
        Ground(0, 46);
        Block(_geometry, "Ceiling", 0, 10, 46, 12);

        // A colonnade open to the burning city.
        for (float x = 3f; x < 46f; x += 8f)
        {
            Prop("temple_column", x, 2f, -3, 2f);
            Prop("banner", x + 4f, 10f, -2, 1.5f);
        }
        foreach (float x in new[] { 7f, 23f, 39f }) Prop("temple_archway", x, 2f, -4, 1.6f);
        Props("temple_statue", 15, 31);
        Props("temple_rubble", 12, 27.5f, 42);
        Flames(11.2f, 28.6f, 43);

        Orbs(9, 18);
        GameObject vader = Place("Enemies/Vader", new Vector3(36f, 2f, 0f));
        LevelFlow flow = Finish("Level4_TheFallenOne", 4f, 4, LevelFlow.Goal.SurviveBoss, new[]
        {
            ("AZUR VOX", "The Temple... there is no one left."),
            ("AZUR VOX", "That presence. Anakin? What have you done?")
        }, new (string, string)[0]);
        var so = new SerializedObject(flow);
        SetLine(so.FindProperty("bossLine"), ("DARTH VADER", "Anakin Skywalker is gone. You are the last one here, General."));
        so.ApplyModifiedPropertiesWithoutUndo();

        var entrance = new GameObject("PlayerEntrance").AddComponent<PlayerEntrance>();
        SetEntrance(entrance, "ForceGather", "ForceBlast", new Color(0.6f, 0.9f, 1f));
        Set(flow, "entrance", entrance);

        Set(vader.GetComponent<BossVader>(), "startWhenPlayerNear", false); // BossEntrance starts the fight
        var bossEntrance = vader.AddComponent<BossEntrance>();
        SetEntrance(bossEntrance, "DarkGather", "DarkBlast", new Color(1f, 0.2f, 0.15f));
        Set(bossEntrance, "smokeVfx", Vfx("DarkSmoke"));
        Set(bossEntrance, "vader", vader.GetComponentInChildren<Animator>().GetComponent<SpriteRenderer>());
        SaveScene("Level4_TheFallenOne");
    }

    // ------------------------------------------------------------------ Menu and ending

    static void StaticCamera()
    {
        GameObject cam = Place("Core/GameCamera", new Vector3(10f, 5.625f, -10f));
        cam.GetComponent<CameraFollow2D>().enabled = false;
    }

    [MenuItem("Tools/Jedi/Phase 4/Main Menu")]
    public static void BuildMainMenu()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        TileSet = "l1_alien_landing";
        MakeLight();
        Scenery("l1_alien_landing");
        _geometry = new GameObject("Geometry").transform;
        _props = new GameObject("Props").transform;
        Block(_geometry, "Ground", -4, 0, 28, 2);
        Prop("jedi_cruiser", 16.5f, 2.1f, 0);
        Prop("alien_tree", 1.5f);
        Prop("alien_bush", 18.8f);
        Prop("Azur", 4.5f, 2f, 3, 1f, MenuIdleController());
        StaticCamera();

        GameObject canvas = NewCanvas("MainMenu", 10);
        var menu = canvas.AddComponent<MainMenu>();
        Img(canvas.transform, "Logo", "ui/logo.png", Top, new Vector2(0f, 4f), new Vector2(620f, 135f));

        RectTransform main = Rect(canvas.transform, "Main", Centre, Vector2.zero, new Vector2(640f, 360f));
        Set(menu, "mainPanel", main.gameObject);
        Set(menu, "newGameButton", MakeButton(main, "New game", new Vector2(0f, 44f)));
        Set(menu, "continueButton", MakeButton(main, "Continue", new Vector2(0f, 6f)));
        Set(menu, "controlsButton", MakeButton(main, "Controls", new Vector2(0f, -32f)));
        Set(menu, "quitButton", MakeButton(main, "Quit", new Vector2(0f, -70f)));
        MakeSoundToggle(main, Vector2.one, new Vector2(-10f, -10f));

        RectTransform controls = Rect(canvas.transform, "Controls", Centre, Vector2.zero, new Vector2(640f, 360f));
        Img(controls, "Panel", "ui/panel_frame.png", Centre, new Vector2(0f, -10f), new Vector2(400f, 230f));
        Text(controls, "Keys", "Move\nSprint\nJump / Double jump\nCrouch\nLightsaber (or fire blaster)\nBlock and deflect\nQuick blaster shot\nSwitch weapon\nForce Heal\nPause",
            Centre, new Vector2(-95f, 8f), new Vector2(170f, 160f), 10.5f, Pale, TextAlignmentOptions.TopLeft);
        Text(controls, "Values", "A / D  or  Left / Right\nHold Left Shift\nSpace\nS  or  Down\nLeft Click  or  J\nHold Right Click  or  K\nE  or  F\nQ  or  1 / 2\nHold H  or  C\nEscape",
            Centre, new Vector2(95f, 8f), new Vector2(170f, 160f), 10.5f, Color.white, TextAlignmentOptions.TopLeft);
        Set(menu, "controlsPanel", controls.gameObject);
        Set(menu, "backButton", MakeButton(controls, "Back", new Vector2(0f, -98f)));
        controls.gameObject.SetActive(false);
        SaveScene(SceneFlow.MainMenu);
    }

    [MenuItem("Tools/Jedi/Phase 4/Ending")]
    public static void BuildEnding()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        StaticCamera();
        GameObject canvas = NewCanvas("Ending", 10);
        Cover(canvas.transform, "Black", Color.black);
        TMP_Text page = Text(canvas.transform, "Page", "", Centre, Vector2.zero, new Vector2(460f, 200f), 15f, new Color(0.85f, 0.9f, 1f), TextAlignmentOptions.Center, true);
        Image title = Img(canvas.transform, "Title", "ui/logo.png", Centre, new Vector2(0f, -30f), new Vector2(620f, 135f));
        var group = title.gameObject.AddComponent<CanvasGroup>();

        var ending = canvas.AddComponent<EndingScreen>();
        Set(ending, "pageText", page);
        Set(ending, "title", group);
        string[] pages =
        {
            "General Azur Vox fell in the halls of the Jedi Temple.",
            "Order 66 reached every corner of the galaxy. Soldiers turned on the generals they had followed for years, and almost no one was spared.",
            "The Jedi were hunted, the Republic became an Empire, and the long dark began.",
            "But the fallen are not forgotten. Somewhere, a few still carry the light."
        };
        var so = new SerializedObject(ending);
        SerializedProperty p = so.FindProperty("pages");
        p.arraySize = pages.Length;
        for (int i = 0; i < pages.Length; i++) p.GetArrayElementAtIndex(i).stringValue = pages[i];
        so.ApplyModifiedPropertiesWithoutUndo();
        SaveScene(SceneFlow.Ending);
    }
}
