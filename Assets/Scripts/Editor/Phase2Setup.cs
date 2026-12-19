using System;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

/// <summary>Builds the Phase 2 prefabs (player, bolts, effects, HUD, camera) and the Phase2_Test scene.</summary>
public static class Phase2Setup
{
    internal const string Art = "Assets/jedi_assets_individual/";
    internal const string Anim = "Assets/Animations/";
    internal const string Prefabs = "Assets/Prefabs/";
    internal static string TileSet = "l1_alien_landing";
    internal static float LevelLength = 60f;
    internal const string TestScene = "Assets/Scenes/Phase2_Test.unity";

    [MenuItem("Tools/Jedi/Phase 2/Run All")]
    public static void RunAll()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        BuildPrefabs();
        BuildTestScene();
    }

    // ------------------------------------------------------------------ Prefabs

    [MenuItem("Tools/Jedi/Phase 2/1 Prefabs")]
    public static void BuildPrefabs()
    {
        foreach (string f in new[] { "VFX", "Projectiles", "UI", "Player", "Core", "Materials" })
            if (!AssetDatabase.IsValidFolder(Prefabs + f)) AssetDatabase.CreateFolder("Assets/Prefabs", f);

        foreach (string v in new[] { "SlashForward", "SlashRising", "SlashOverhead", "SlashSpin", "DoubleJumpRing",
                     "HitSpark", "MuzzleFlash", "BlockShield", "ForceHeal", "DroidExplosion" }) BuildVfx(v, v);
        // slash_rising is cropped and cuts through the floor, so the rising swing uses the forward arc upside down.
        BuildVfx("SlashUpward", "SlashForward", true);
        BuildBolt("BoltPlayer", "LaserPlayer");
        BuildBolt("BoltEnemy", "LaserEnemy");
        BuildPlayer();
        BuildHud();
        BuildCamera();
        Phase3Setup.PatchPhase2Prefabs(); // rebuilding from scratch drops the Phase 3 additions
        AssetDatabase.SaveAssets();
        Debug.Log("[Phase2] Prefabs built.");
    }

    internal static void BuildVfx(string name, string animation, bool flipY = false)
    {
        var go = new GameObject(name);
        AddAnimatedSprite(go, Anim + "VFX/" + animation + ".controller", GameLayers.Sorting.VFX);
        go.GetComponent<SpriteRenderer>().flipY = flipY;
        go.AddComponent<OneShotVfx>();
        Save(go, "VFX/" + name);
    }

    internal static void BuildBolt(string name, string animation)
    {
        var go = new GameObject(name) { layer = GameLayers.Projectile };
        AddAnimatedSprite(go, Anim + "Projectiles/" + animation + ".controller", GameLayers.Sorting.Projectiles);
        var body = go.AddComponent<Rigidbody2D>();
        body.bodyType = RigidbodyType2D.Kinematic;
        body.interpolation = RigidbodyInterpolation2D.Interpolate;
        var box = go.AddComponent<BoxCollider2D>();
        box.isTrigger = true;
        box.size = new Vector2(0.5f, 0.15f);
        var bolt = go.AddComponent<Projectile>();
        Set(bolt, "reflectedAnimation", Load<RuntimeAnimatorController>(Anim + "Projectiles/LaserReflected.controller"));
        Set(bolt, "impactVfx", Vfx("HitSpark"));
        Save(go, "Projectiles/" + name);
    }

    internal static void BuildPlayer()
    {
        var go = new GameObject("Player") { layer = GameLayers.Player, tag = "Player" };
        var body = go.AddComponent<Rigidbody2D>();
        body.gravityScale = 3.5f;
        body.freezeRotation = true;
        body.interpolation = RigidbodyInterpolation2D.Interpolate;
        body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        body.sleepMode = RigidbodySleepMode2D.NeverSleep;
        var capsule = go.AddComponent<CapsuleCollider2D>();
        capsule.size = new Vector2(0.55f, 1.5f);
        capsule.offset = new Vector2(0f, 0.75f);
        capsule.sharedMaterial = NoFriction();

        var visual = new GameObject("Visual") { layer = GameLayers.Player };
        visual.transform.SetParent(go.transform, false);
        AddAnimatedSprite(visual, Anim + "Player/AzurVox.controller", GameLayers.Sorting.Characters, 10);
        visual.GetComponent<SpriteRenderer>().sprite = Frames(Art + "characters/player_azur_vox/idle")[0];

        ParticleSystem burst = Particles(go.transform, "DoubleJumpBurst", "particles/force_ripple/force_ripple_00.png", Vector3.zero);
        {
            var main = burst.main;
            main.duration = 0.3f; main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2f, 5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.15f, 0.4f);
            var emission = burst.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 24) });
            var shape = burst.shape;
            shape.shapeType = ParticleSystemShapeType.Circle; shape.radius = 0.25f;
        }
        ParticleSystem aura = Particles(go.transform, "HealAura", "particles/heal_sparkle/heal_sparkle_00.png", new Vector3(0f, 0.1f, 0f));
        {
            var main = aura.main;
            main.loop = true; main.startSpeed = 0f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.7f, 1.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.15f, 0.35f);
            var emission = aura.emission;
            emission.rateOverTime = 22f;
            var shape = aura.shape;
            shape.shapeType = ParticleSystemShapeType.Box; shape.scale = new Vector3(1.3f, 0.2f, 0.01f);
            var velocity = aura.velocityOverLifetime;
            velocity.enabled = true; velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(0f, 0f);
            velocity.y = new ParticleSystem.MinMaxCurve(1f, 2f);
            velocity.z = new ParticleSystem.MinMaxCurve(0f, 0f);
        }
        ParticleSystem trail = Particles(visual.transform, "BoostTrail", "particles/ember/ember_00.png", new Vector3(0.55f, 1.3f, 0f));
        {
            var main = trail.main;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.3f, 0.6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.3f);
            var emission = trail.emission;
            emission.rateOverTime = 35f;
            var shape = trail.shape;
            shape.shapeType = ParticleSystemShapeType.Circle; shape.radius = 0.25f;
        }

        go.AddComponent<PlayerStats>();
        var controller = go.AddComponent<PlayerController>();
        Set(controller, "visual", visual.transform);
        Set(controller, "animator", visual.GetComponent<Animator>());
        Set(controller, "doubleJumpVfx", Vfx("DoubleJumpRing"));
        Set(controller, "doubleJumpBurst", burst);
        Set(controller, "healVfx", Vfx("ForceHeal"));
        Set(controller, "healAura", aura);

        var combat = go.AddComponent<PlayerCombat>();
        var so = new SerializedObject(combat);
        SerializedProperty swings = so.FindProperty("swings");
        swings.arraySize = 3;
        SetSwing(swings.GetArrayElementAtIndex(0), 20f, 0.27f, 0.07f, 0.2f, new Vector2(0.85f, 0.8f), new Vector2(1.5f, 1.5f), 2f, "SlashForward", 0.05f);
        SetSwing(swings.GetArrayElementAtIndex(1), 20f, 0.27f, 0.05f, 0.2f, new Vector2(0.85f, 0.9f), new Vector2(1.5f, 1.7f), 2f, "SlashUpward", 0.02f);
        SetSwing(swings.GetArrayElementAtIndex(2), 35f, 0.34f, 0.13f, 0.28f, new Vector2(0.95f, 0.9f), new Vector2(1.7f, 1.8f), 6f, "SlashOverhead", 0.08f);
        so.ApplyModifiedPropertiesWithoutUndo();
        Set(combat, "hitVfx", Vfx("HitSpark"));
        Set(combat, "deflectVfx", Vfx("BlockShield"));
        Set(combat, "muzzleVfx", Vfx("MuzzleFlash"));
        Set(combat, "boltPrefab", Load<GameObject>(Prefabs + "Projectiles/BoltPlayer.prefab").GetComponent<Projectile>());
        Set(combat, "boostTrail", trail);
        Save(go, "Player/Player");
    }

    internal static void SetSwing(SerializedProperty s, float damage, float duration, float from, float to, Vector2 center, Vector2 size, float knockback, string vfx, float vfxDelay)
    {
        s.FindPropertyRelative("damage").floatValue = damage;
        s.FindPropertyRelative("duration").floatValue = duration;
        s.FindPropertyRelative("activeFrom").floatValue = from;
        s.FindPropertyRelative("activeTo").floatValue = to;
        s.FindPropertyRelative("hitCenter").vector2Value = center;
        s.FindPropertyRelative("hitSize").vector2Value = size;
        s.FindPropertyRelative("knockback").floatValue = knockback;
        s.FindPropertyRelative("slashVfx").objectReferenceValue = Vfx(vfx);
        s.FindPropertyRelative("slashDelay").floatValue = vfxDelay;
    }

    internal static void BuildCamera()
    {
        var go = new GameObject("GameCamera") { tag = "MainCamera" };
        var cam = go.AddComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = 5.625f; // 360px of art at 32 pixels per unit
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.04f, 0.05f, 0.1f);
        go.AddComponent<AudioListener>();
        go.AddComponent<CameraFollow2D>();
        go.transform.position = new Vector3(0f, 0f, -10f);
        Save(go, "Core/GameCamera");
    }

    // ------------------------------------------------------------------ HUD

    internal static void BuildHud()
    {
        var go = new GameObject("HUD", typeof(Canvas), typeof(CanvasScaler)) { layer = LayerMask.NameToLayer("UI") };
        go.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        go.GetComponent<Canvas>().sortingOrder = 10;
        var scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(640f, 360f);
        scaler.matchWidthOrHeight = 0.5f;
        scaler.referencePixelsPerUnit = 32f;
        var hud = go.AddComponent<HUDController>();
        Transform root = go.transform;
        Vector2 topLeft = new Vector2(0f, 1f), topRight = Vector2.one, top = new Vector2(0.5f, 1f);

        Image tint = FullScreen(root, "LowHealthTint", null);
        tint.color = new Color(0.85f, 0f, 0.05f, 0f);
        Set(hud, "lowHealthTint", tint);
        Set(hud, "damageVignette", FullScreen(root, "DamageVignette", "ui/damage_vignette_red.png"));
        Set(hud, "healVignette", FullScreen(root, "HealVignette", "ui/force_vignette_blue.png"));

        Meter(hud, root, "Health", -8f, "ui/icon_health.png", "ui/health_bar_frame.png", "ui/health_bar_fill.png", "healthFill", "healthText");
        Meter(hud, root, "Force", -34f, "ui/icon_force.png", "ui/force_bar_frame.png", "ui/force_bar_fill.png", "forceFill", "forceText");
        Set(hud, "saberIcon", Img(root, "SaberIcon", "ui/icon_lightsaber.png", topLeft, new Vector2(8f, -62f), new Vector2(32f, 32f)));
        Set(hud, "blasterIcon", Img(root, "BlasterIcon", "ui/icon_blaster.png", topLeft, new Vector2(44f, -62f), new Vector2(32f, 32f)));

        Img(root, "ChipIcon", "ui/icon_memory_chip.png", topRight, new Vector2(-52f, -8f), new Vector2(24f, 24f));
        Set(hud, "chipText", Label(root, "ChipText", topRight, new Vector2(-4f, -8f), new Vector2(46f, 24f), TextAlignmentOptions.MidlineLeft));
        Img(root, "OrbIcon", "collectibles/force_orb/force_orb_00.png", topRight, new Vector2(-50f, -34f), new Vector2(28f, 28f));
        Set(hud, "orbText", Label(root, "OrbText", topRight, new Vector2(-4f, -36f), new Vector2(46f, 24f), TextAlignmentOptions.MidlineLeft));

        RectTransform boost = Rect(root, "Boost", top, new Vector2(0f, -8f), new Vector2(136f, 34f));
        Img(boost, "Frame", "ui/force_bar_frame.png", top, Vector2.zero, new Vector2(136f, 20f));
        Image fill = Img(boost, "Fill", null, top, new Vector2(0f, -6f), new Vector2(124f, 8f));
        fill.sprite = WhiteSprite();
        fill.color = new Color(1f, 0.6f, 0.15f);
        MakeFilled(fill);
        Set(hud, "boostGroup", boost.gameObject);
        Set(hud, "boostFill", fill);
        Set(hud, "boostText", Label(boost, "Text", top, new Vector2(0f, -20f), new Vector2(136f, 14f), TextAlignmentOptions.Center, 10f));
        boost.gameObject.SetActive(false);
        Save(go, "UI/HUD");
    }

    internal static void Meter(HUDController hud, Transform root, string name, float y, string icon, string frame, string fill, string fillField, string textField)
    {
        var corner = new Vector2(0f, 1f);
        Img(root, name + "Icon", icon, corner, new Vector2(8f, y), new Vector2(24f, 24f));
        Image frameImage = Img(root, name + "Bar", frame, corner, new Vector2(36f, y - 2f), new Vector2(136f, 20f));
        Image fillImage = Img(frameImage.transform, "Fill", fill, corner, new Vector2(6f, -6f), new Vector2(124f, 8f));
        MakeFilled(fillImage);
        Set(hud, fillField, fillImage);
        Set(hud, textField, Label(root, name + "Text", corner, new Vector2(176f, y), new Vector2(40f, 24f), TextAlignmentOptions.MidlineLeft));
    }

    /// <summary>Plain white sprite for tinted bars; filled Images need a sprite to work at all.</summary>
    internal static Sprite WhiteSprite()
    {
        const string path = Prefabs + "UI/white.png";
        if (!File.Exists(path))
        {
            var tex = new Texture2D(4, 4);
            tex.SetPixels(Enumerable.Repeat(Color.white, 16).ToArray());
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.SaveAndReimport();
        }
        return Load<Sprite>(path);
    }

    internal static void MakeFilled(Image i)
    {
        i.type = Image.Type.Filled;
        i.fillMethod = Image.FillMethod.Horizontal;
        i.fillOrigin = (int)Image.OriginHorizontal.Left;
    }

    internal static RectTransform Rect(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size)
    {
        var rt = new GameObject(name, typeof(RectTransform)) { layer = LayerMask.NameToLayer("UI") }.GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
        rt.anchoredPosition = position;
        rt.sizeDelta = size;
        return rt;
    }

    internal static Image Img(Transform parent, string name, string sprite, Vector2 anchor, Vector2 position, Vector2 size)
    {
        var image = Rect(parent, name, anchor, position, size).gameObject.AddComponent<Image>();
        if (sprite != null) image.sprite = Load<Sprite>(Art + sprite);
        image.raycastTarget = false;
        return image;
    }

    internal static Image FullScreen(Transform parent, string name, string sprite)
    {
        Image image = Img(parent, name, sprite, Vector2.zero, Vector2.zero, Vector2.zero);
        image.rectTransform.anchorMax = Vector2.one;
        image.color = new Color(1f, 1f, 1f, 0f);
        return image;
    }

    internal static TMP_Text Label(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size, TextAlignmentOptions align, float fontSize = 14f)
    {
        var text = Rect(parent, name, anchor, position, size).gameObject.AddComponent<TextMeshProUGUI>();
        text.fontSize = fontSize;
        text.fontStyle = FontStyles.Bold;
        text.alignment = align;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.raycastTarget = false;
        text.text = "0";
        return text;
    }

    // ------------------------------------------------------------------ Test scene

    [MenuItem("Tools/Jedi/Phase 2/2 Test Scene")]
    public static void BuildTestScene()
    {
        TileSet = "l1_alien_landing";
        LevelLength = 60f;
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        var lightGo = new GameObject("Global Light 2D");
        var light = lightGo.AddComponent<Light2D>();
        light.lightType = Light2D.LightType.Global;
        LightAllSortingLayers(light);

        var level = new GameObject("LevelSettings").AddComponent<LevelSettings>();
        Set(level, "blasterUnlocked", true);
        Set(level, "doubleJumpUnlocked", true);
        Set(level, "memoryChipsRequired", 5);

        const string bg = Art + "backgrounds/l1_alien_landing/l1_alien_landing_";
        Backdrop("Sky", bg + "sky.png", 0);
        Backdrop("Far", bg + "far.png", 1);
        Backdrop("Mid", bg + "mid.png", 2);

        var geometry = new GameObject("Geometry").transform;
        Block(geometry, "Ground", 0, 0, 60, 2);
        Block(geometry, "WallLeft", -1, 0, 1, 14);
        Block(geometry, "WallRight", 60, 0, 1, 14);
        Block(geometry, "StepLow", 15, 2, 3, 1);
        Block(geometry, "Platform", 19, 4, 4, 1);
        Block(geometry, "LedgeNeedsDoubleJump", 44, 2, 6, 5);

        GameObject player = Place("Player/Player", new Vector3(4f, 2f, 0f));
        GameObject cam = Place("Core/GameCamera", new Vector3(10f, 5.6f, -10f));
        var follow = cam.GetComponent<CameraFollow2D>();
        Set(follow, "target", player.transform);
        Set(follow, "minBounds", Vector2.zero);
        Set(follow, "maxBounds", new Vector2(60f, 14f));
        Place("UI/HUD", Vector3.zero);

        Droid("Droid_Passive", 10f, "Droid/Droid.controller", PracticeDroid.Behaviour.Passive, 100f, 0f);
        Droid("Droid_Shooter", 30f, "Droid/DroidMk1Ranged.overrideController", PracticeDroid.Behaviour.Shooter, 60f, 9f);
        Droid("Droid_Striker", 41f, "Droid/Droid.controller", PracticeDroid.Behaviour.Striker, 60f, 1.8f);

        new GameObject("TestControls").AddComponent<Phase2TestControls>();
        EditorSceneManager.SaveScene(scene, TestScene);
        Debug.Log("[Phase2] Test scene saved to " + TestScene);
    }

    internal static void LightAllSortingLayers(Light2D light)
    {
        var so = new SerializedObject(light);
        SerializedProperty p = so.FindProperty("m_ApplyToSortingLayers");
        int[] ids = SortingLayer.layers.Select(l => l.id).ToArray();
        p.arraySize = ids.Length;
        for (int i = 0; i < ids.Length; i++) p.GetArrayElementAtIndex(i).intValue = ids[i];
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    internal static void Backdrop(string name, string sprite, int order)
    {
        var go = new GameObject("Background_" + name);
        go.transform.position = new Vector3(LevelLength * 0.5f, 5.625f + (order == 0 ? 1.4f : 0f), 0f);
        var r = go.AddComponent<SpriteRenderer>();
        r.sprite = Load<Sprite>(sprite);
        r.drawMode = SpriteDrawMode.Tiled;
        r.size = new Vector2(LevelLength + 20f, 11.25f);
        r.sortingLayerName = GameLayers.Sorting.Background;
        r.sortingOrder = order;
    }

    /// <summary>Solid tiled block; x and y are the bottom-left corner.</summary>
    internal static void Block(Transform parent, string name, float x, float y, float width, float height)
    {
        var go = new GameObject(name) { layer = GameLayers.Ground };
        go.transform.SetParent(parent);
        go.transform.position = new Vector3(x + width * 0.5f, y + height * 0.5f, 0f);
        go.AddComponent<BoxCollider2D>().size = new Vector2(width, height);
        Tiled(go.transform, "Top", "ground_top", height * 0.5f - 0.5f, new Vector2(width, 1f));
        if (height > 1f) Tiled(go.transform, "Fill", "ground_fill", -0.5f, new Vector2(width, height - 1f));
    }

    internal static void Tiled(Transform parent, string name, string tile, float y, Vector2 size)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = new Vector3(0f, y, 0f);
        var r = go.AddComponent<SpriteRenderer>();
        r.sprite = Load<Sprite>(Art + "tiles/" + TileSet + "/" + tile + ".png");
        r.drawMode = SpriteDrawMode.Tiled;
        r.size = size;
        r.sortingLayerName = GameLayers.Sorting.Environment;
    }

    internal static void Droid(string name, float x, string animation, PracticeDroid.Behaviour behaviour, float health, float range)
    {
        var go = new GameObject(name) { layer = GameLayers.Enemy };
        go.transform.position = new Vector3(x, 2f, 0f);
        var capsule = go.AddComponent<CapsuleCollider2D>();
        capsule.size = new Vector2(0.6f, 1.5f);
        capsule.offset = new Vector2(0f, 0.75f);
        var visual = new GameObject("Visual") { layer = GameLayers.Enemy };
        visual.transform.SetParent(go.transform, false);
        AddAnimatedSprite(visual, Anim + animation, GameLayers.Sorting.Characters);
        var droid = go.AddComponent<PracticeDroid>();
        Set(droid, "behaviour", (int)behaviour);
        Set(droid, "maxHealth", health);
        Set(droid, "range", range);
        Set(droid, "visual", visual.transform);
        Set(droid, "animator", visual.GetComponent<Animator>());
        Set(droid, "boltPrefab", Load<GameObject>(Prefabs + "Projectiles/BoltEnemy.prefab").GetComponent<Projectile>());
    }

    // ------------------------------------------------------------------ Shared helpers

    internal static void AddAnimatedSprite(GameObject go, string controller, string sortingLayer, int order = 0)
    {
        var r = go.AddComponent<SpriteRenderer>();
        r.sortingLayerName = sortingLayer;
        r.sortingOrder = order;
        go.AddComponent<Animator>().runtimeAnimatorController = Load<RuntimeAnimatorController>(controller);
    }

    internal static ParticleSystem Particles(Transform parent, string name, string sprite, Vector3 position)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position;
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var fade = ps.colorOverLifetime;
        fade.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.5f), new GradientAlphaKey(0f, 1f) });
        fade.color = gradient;
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sortingLayerName = GameLayers.Sorting.VFX;
        r.sharedMaterial = ParticleMaterial(name, sprite);
        return ps;
    }

    internal static Material ParticleMaterial(string name, string sprite)
    {
        string path = Prefabs + "Materials/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
            if (shader == null) throw new InvalidOperationException("URP 2D unlit shader not found");
            m = new Material(shader);
            AssetDatabase.CreateAsset(m, path);
        }
        m.mainTexture = Load<Texture2D>(Art + sprite);
        EditorUtility.SetDirty(m);
        return m;
    }

    internal static PhysicsMaterial2D NoFriction()
    {
        const string path = Prefabs + "Materials/NoFriction.physicsMaterial2D";
        var m = AssetDatabase.LoadAssetAtPath<PhysicsMaterial2D>(path);
        if (m != null) return m;
        m = new PhysicsMaterial2D("NoFriction") { friction = 0f, bounciness = 0f };
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    internal static Sprite[] Frames(string folder) =>
        Directory.GetFiles(folder, "*.png").OrderBy(p => p).Select(p => Load<Sprite>(p.Replace('\\', '/'))).ToArray();

    internal static GameObject Vfx(string name) => Load<GameObject>(Prefabs + "VFX/" + name + ".prefab");

    internal static T Load<T>(string path) where T : Object
    {
        var asset = AssetDatabase.LoadAssetAtPath<T>(path);
        if (asset == null) throw new FileNotFoundException("Missing " + typeof(T).Name + " at " + path);
        return asset;
    }

    internal static void Save(GameObject go, string name)
    {
        PrefabUtility.SaveAsPrefabAsset(go, Prefabs + name + ".prefab");
        Object.DestroyImmediate(go);
    }

    internal static GameObject Place(string prefab, Vector3 position)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>(Prefabs + prefab + ".prefab"));
        go.transform.position = position;
        return go;
    }

    internal static void Set(Object target, string field, object value)
    {
        var so = new SerializedObject(target);
        SerializedProperty p = so.FindProperty(field);
        if (p == null) throw new ArgumentException(target.GetType().Name + " has no field " + field);
        switch (value)
        {
            case Object o: p.objectReferenceValue = o; break;
            case bool b: p.boolValue = b; break;
            case int i: p.intValue = i; break; // also covers enums
            case float f: p.floatValue = f; break;
            case Vector2 v: p.vector2Value = v; break;
            case Color c: p.colorValue = c; break;
            default: throw new ArgumentException("Unsupported value for " + field);
        }
        so.ApplyModifiedPropertiesWithoutUndo();
    }
}
