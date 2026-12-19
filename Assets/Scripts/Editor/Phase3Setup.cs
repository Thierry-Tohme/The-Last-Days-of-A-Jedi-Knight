using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;
using static Phase2Setup;
using Object = UnityEngine.Object;

/// <summary>Builds the Phase 3 prefabs (effects, pickups, hazards, enemies, Vader), the sound library and two test scenes.</summary>
public static class Phase3Setup
{
    const string Scenes = "Assets/Scenes/";

    [MenuItem("Tools/Jedi/Phase 3/Run All")]
    public static void RunAll()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        BuildPhase3Prefabs();
        BuildTestScenes();
    }

    [MenuItem("Tools/Jedi/Phase 3/1 Prefabs")]
    public static void BuildPhase3Prefabs()
    {
        foreach (string f in new[] { "Enemies", "World" })
            if (!AssetDatabase.IsValidFolder(Prefabs + f)) AssetDatabase.CreateFolder("Assets/Prefabs", f);

        BuildParticles();
        PatchPhase2Prefabs();
        BuildPickups();
        BuildWorld();
        BuildEnemies();
        BuildVader();
        BuildSoundLibrary();
        AssetDatabase.SaveAssets();
        Debug.Log("[Phase3] Prefabs built.");
    }

    // ------------------------------------------------------------------ Particles

    static void BuildParticles()
    {
        Burst("ImpactSparks", "spark/spark_00", 10, 0.15f, 0.35f, 3f, 8f, 0.12f, 0.3f, 1f, Color.white);
        Burst("SaberClash", "spark/spark_00", 24, 0.2f, 0.45f, 4f, 11f, 0.2f, 0.45f, 1f, new Color(0.75f, 0.95f, 1f));
        Burst("DroidDebris", "droid_debris/droid_debris_05", 12, 0.6f, 1.1f, 3f, 8f, 0.2f, 0.45f, 2.5f, Color.white, spin: true);
        Burst("Smoke", "smoke_puff/smoke_puff_03", 8, 0.6f, 1.2f, 0.4f, 1.5f, 0.5f, 1.1f, -0.1f, new Color(1f, 1f, 1f, 0.7f));
        Burst("DustPuff", "dust_puff/dust_puff_02", 8, 0.25f, 0.5f, 0.6f, 2f, 0.25f, 0.5f, -0.05f, new Color(1f, 1f, 1f, 0.7f), flat: true);
        Burst("PickupSparkle", "heal_sparkle/heal_sparkle_00", 14, 0.3f, 0.6f, 1f, 3.5f, 0.15f, 0.35f, 0f, Color.white);
        Burst("ForceWave", "force_ripple/force_ripple_02", 12, 0.3f, 0.5f, 5f, 16f, 0.5f, 1.2f, 0f, Color.white, forward: true);
        // Explosions throw debris and leave smoke.
        Patch("VFX/DroidDebris", root => PrefabUtility.InstantiatePrefab(Vfx("Smoke"), root.transform));

        // Loops until destroyed, unlike the one-shot effects.
        var choke = new GameObject("ForceChokeLoop");
        AddAnimatedSprite(choke, Anim + "VFX/ForceChoke.controller", GameLayers.Sorting.VFX);
        choke.transform.localScale = Vector3.one * 0.55f;
        Save(choke, "VFX/ForceChokeLoop");
    }

    internal static void Burst(string name, string sprite, int count, float minLife, float maxLife, float minSpeed, float maxSpeed,
        float minSize, float maxSize, float gravity, Color color, bool spin = false, bool flat = false, bool forward = false)
    {
        var holder = new GameObject("holder");
        ParticleSystem ps = Particles(holder.transform, name, "particles/" + sprite + ".png", Vector3.zero);
        ParticleSystem.MainModule main = ps.main;
        main.loop = false;
        main.duration = 0.2f;
        main.playOnAwake = true;
        main.stopAction = ParticleSystemStopAction.Destroy;
        main.startLifetime = new ParticleSystem.MinMaxCurve(minLife, maxLife);
        main.startSpeed = new ParticleSystem.MinMaxCurve(minSpeed, maxSpeed);
        main.startSize = new ParticleSystem.MinMaxCurve(minSize, maxSize);
        main.startColor = color;
        main.gravityModifier = gravity;
        if (spin) main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        ParticleSystem.EmissionModule emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, count) });
        ParticleSystem.ShapeModule shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = flat ? 0.3f : 0.15f;
        if (flat) shape.scale = new Vector3(1f, 0.15f, 1f);
        if (forward)
        {
            shape.arc = 50f;
            shape.rotation = new Vector3(0f, 0f, -25f); // a 50 degree fan centred on the effect's right
        }
        ps.transform.SetParent(null);
        Object.DestroyImmediate(holder);
        Save(ps.gameObject, "VFX/" + name);
    }

    // ------------------------------------------------------------------ Additions to Phase 2 prefabs

    /// <summary>Adds Phase 3 parts to the existing prefabs without touching any values tuned by hand.</summary>
    internal static void PatchPhase2Prefabs()
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs + "VFX/DustPuff.prefab") == null) return; // Phase 3 not built yet

        Patch("VFX/HitSpark", go => Set(go.GetComponent<OneShotVfx>(), "particles", Vfx("ImpactSparks")));
        Patch("VFX/DroidExplosion", go => Set(go.GetComponent<OneShotVfx>(), "particles", Vfx("DroidDebris")));
        Patch("Player/Player", go =>
        {
            if (go.GetComponent<PlayerRespawn>() == null) go.AddComponent<PlayerRespawn>();
            Set(go.GetComponent<PlayerCombat>(), "clashVfx", Vfx("SaberClash"));
            Set(go.GetComponent<PlayerController>(), "dustVfx", Vfx("DustPuff"));
        });
        Patch("UI/HUD", go =>
        {
            var hud = go.GetComponent<HUDController>();
            if (go.transform.Find("EnemyText") == null)
                Set(hud, "enemyText", Label(go.transform, "EnemyText", Vector2.one, new Vector2(-10f, -66f), new Vector2(100f, 14f), TextAlignmentOptions.MidlineRight, 10f));
            if (go.transform.Find("Boss") != null) return;
            var bottom = new Vector2(0.5f, 0f);
            RectTransform group = Rect(go.transform, "Boss", bottom, new Vector2(0f, 10f), new Vector2(420f, 40f));
            Img(group, "Frame", "ui/boss_bar_frame.png", bottom, Vector2.zero, new Vector2(420f, 22f));
            Image fill = Img(group, "Fill", "ui/boss_bar_fill.png", bottom, new Vector2(0f, 6f), new Vector2(408f, 10f));
            MakeFilled(fill);
            Label(group, "Name", bottom, new Vector2(0f, 23f), new Vector2(420f, 16f), TextAlignmentOptions.Center, 12f).text = "DARTH VADER";
            Set(hud, "bossGroup", group.gameObject);
            Set(hud, "bossFill", fill);
            group.gameObject.SetActive(false);
        });
    }

    internal static void Patch(string prefab, Action<GameObject> edit)
    {
        string path = Prefabs + prefab + ".prefab";
        GameObject root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            edit(root);
            PrefabUtility.SaveAsPrefabAsset(root, path);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    // ------------------------------------------------------------------ Pickups and world objects

    static void BuildPickups()
    {
        PickupPrefab("ForceOrb", Pickup.Kind.ForceOrb);
        PickupPrefab("MemoryChip", Pickup.Kind.MemoryChip);
        PickupPrefab("SaberBoost", Pickup.Kind.SaberBoost);
    }

    static void PickupPrefab(string name, Pickup.Kind kind)
    {
        var go = new GameObject(name);
        AddAnimatedSprite(go, Anim + "Pickups/" + name + ".controller", GameLayers.Sorting.Characters, 20);
        Trigger(go, Vector2.zero, new Vector2(0.9f, 0.9f));
        var pickup = go.AddComponent<Pickup>();
        Set(pickup, "kind", (int)kind);
        Set(pickup, "collectVfx", Vfx("PickupSparkle"));
        Save(go, "World/" + name);
    }

    static void BuildWorld()
    {
        var checkpoint = new GameObject("Checkpoint");
        AddAnimatedSprite(checkpoint, Anim + "Pickups/CheckpointInactive.controller", GameLayers.Sorting.Props);
        Trigger(checkpoint, new Vector2(0f, 1f), new Vector2(1f, 2f));
        var c = checkpoint.AddComponent<Checkpoint>();
        Set(c, "animator", checkpoint.GetComponent<Animator>());
        Set(c, "activeAnimation", Load<RuntimeAnimatorController>(Anim + "Pickups/CheckpointActive.controller"));
        Set(c, "activateVfx", Vfx("PickupSparkle"));
        Save(checkpoint, "World/Checkpoint");

        var kill = new GameObject("KillZone");
        Trigger(kill, Vector2.zero, new Vector2(10f, 2f));
        kill.AddComponent<KillZone>();
        Save(kill, "World/KillZone");

        var spikes = new GameObject("Spikes");
        var r = spikes.AddComponent<SpriteRenderer>();
        r.sprite = Load<Sprite>(Art + "tiles/l1_alien_landing/spikes.png");
        r.sortingLayerName = GameLayers.Sorting.Environment;
        Trigger(spikes, new Vector2(0f, -0.2f), new Vector2(0.8f, 0.5f));
        spikes.AddComponent<Spikes>();
        Save(spikes, "World/Spikes");
    }

    internal static void Trigger(GameObject go, Vector2 offset, Vector2 size)
    {
        var box = go.AddComponent<BoxCollider2D>();
        box.isTrigger = true;
        box.offset = offset;
        box.size = size;
    }

    // ------------------------------------------------------------------ Enemies

    static void BuildEnemies()
    {
        const string d = "Droid/", c = "Clone/";
        Melee("DroidMk1Melee", d + "Droid.controller", true, 60f, 2.4f, 10f, 0.4f, 1.1f);
        Melee("DroidMk2Melee", d + "DroidMk2Melee.overrideController", true, 80f, 2.9f, 12f, 0.35f, 0.95f);
        Melee("CloneMelee", c + "Clone.controller", false, 100f, 4.4f, 18f, 0.22f, 0.7f);
        Ranged("DroidMk1Ranged", d + "DroidMk1Ranged.overrideController", true, 45f, 1.8f, 8f, 0.5f, 1.8f, 5f, 1);
        Ranged("DroidMk2Ranged", d + "DroidMk2Ranged.overrideController", true, 60f, 2.2f, 10f, 0.4f, 1.5f, 3.5f, 1);
        Ranged("CloneRanged", c + "CloneRanged.overrideController", false, 80f, 3.6f, 12f, 0.3f, 1.2f, 1f, 2);
    }

    static void Melee(string name, string animation, bool droid, float health, float speed, float damage, float telegraph, float cooldown)
    {
        var e = Enemy<MeleeEnemy>(name, animation, droid, health, speed);
        Set(e, "damage", damage);
        Set(e, "telegraphTime", telegraph);
        Set(e, "cooldown", cooldown);
        Save(e.gameObject, "Enemies/" + name);
    }

    static void Ranged(string name, string animation, bool droid, float health, float speed, float damage, float aim, float cooldown, float spread, int burst)
    {
        var e = Enemy<RangedEnemy>(name, animation, droid, health, speed);
        Set(e, "damage", damage);
        Set(e, "aimTime", aim);
        Set(e, "cooldown", cooldown);
        Set(e, "spread", spread);
        Set(e, "shotsPerBurst", burst);
        Set(e, "tracksCrouch", !droid);
        Set(e, "boltPrefab", Load<GameObject>(Prefabs + "Projectiles/BoltEnemy.prefab").GetComponent<Projectile>());
        Set(e, "muzzleVfx", Vfx("MuzzleFlash"));
        Save(e.gameObject, "Enemies/" + name);
    }

    static T Enemy<T>(string name, string animation, bool droid, float health, float speed) where T : EnemyBase
    {
        GameObject go = Body(name, animation, new Vector2(0.6f, 1.5f), 0, out GameObject visual);
        var e = go.AddComponent<T>();
        Set(e, "maxHealth", health);
        Set(e, "chaseSpeed", speed);
        Set(e, "detectRange", droid ? 9f : 10f);
        Set(e, "staggerCooldown", droid ? 0f : 1.2f); // clones can't be stun-locked
        Set(e, "visual", visual.transform);
        Set(e, "animator", visual.GetComponent<Animator>());
        Set(e, "sprite", visual.GetComponent<SpriteRenderer>());
        Set(e, "deathVfx", Vfx(droid ? "DroidExplosion" : "DustPuff"));
        Set(e, "deathSound", (int)(droid ? SoundId.DroidDeath : SoundId.CloneDeath));
        if (droid) Set(e, "guaranteedDrop", WorldPickup("MemoryChip"));
        Set(e, "chanceDrop", WorldPickup("ForceOrb"));
        Set(e, "dropChance", droid ? 0.35f : 0.5f);
        return e;
    }

    static GameObject Body(string name, string animation, Vector2 size, int order, out GameObject visual)
    {
        var go = new GameObject(name) { layer = GameLayers.Enemy };
        var body = go.AddComponent<Rigidbody2D>();
        body.gravityScale = 3.5f;
        body.freezeRotation = true;
        body.interpolation = RigidbodyInterpolation2D.Interpolate;
        body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        var capsule = go.AddComponent<CapsuleCollider2D>();
        capsule.size = size;
        capsule.offset = new Vector2(0f, size.y * 0.5f);
        capsule.sharedMaterial = NoFriction();
        visual = new GameObject("Visual") { layer = GameLayers.Enemy };
        visual.transform.SetParent(go.transform, false);
        AddAnimatedSprite(visual, Anim + animation, GameLayers.Sorting.Characters, order);
        return go;
    }

    static Pickup WorldPickup(string name) => Load<GameObject>(Prefabs + "World/" + name + ".prefab").GetComponent<Pickup>();

    static void BuildVader()
    {
        // The art pack has no loose saber, so the thrown one is a spinning blade inside a red-tinted slash ring.
        var saber = new GameObject("VaderThrownSaber");
        Part(saber.transform, "Ring", Load<Sprite>(Art + "effects/slash_spin/slash_spin_02.png"), Vector3.one * 0.45f, new Color(1f, 0.25f, 0.25f, 0.55f), 0);
        Part(saber.transform, "Glow", WhiteSprite(), Vector3.one, new Color(1f, 0.15f, 0.15f), 1, new Vector2(1.15f, 0.17f));
        Part(saber.transform, "Core", WhiteSprite(), Vector3.one, new Color(1f, 0.9f, 0.9f), 2, new Vector2(1.05f, 0.07f));
        saber.AddComponent<ThrownSaber>();
        Save(saber, "Enemies/VaderThrownSaber");

        GameObject go = Body("Vader", "Vader/Vader.controller", new Vector2(0.8f, 2.2f), 5, out GameObject visual);
        var boss = go.AddComponent<BossVader>();
        Set(boss, "visual", visual.transform);
        Set(boss, "animator", visual.GetComponent<Animator>());
        Set(boss, "sprite", visual.GetComponent<SpriteRenderer>());
        Set(boss, "saberPrefab", Load<GameObject>(Prefabs + "Enemies/VaderThrownSaber.prefab").GetComponent<ThrownSaber>());
        Set(boss, "pushVfx", Vfx("ForceWave"));
        Set(boss, "chokeVfx", Vfx("ForceChokeLoop"));
        Save(go, "Enemies/Vader");
    }

    static void Part(Transform parent, string name, Sprite sprite, Vector3 scale, Color color, int order, Vector2? size = null)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var r = go.AddComponent<SpriteRenderer>();
        r.sprite = sprite;
        r.color = color;
        r.sortingLayerName = GameLayers.Sorting.Projectiles;
        r.sortingOrder = order;
        // Scale to an exact world size when one is given.
        go.transform.localScale = size.HasValue
            ? new Vector3(size.Value.x / sprite.bounds.size.x, size.Value.y / sprite.bounds.size.y, 1f)
            : scale;
    }

    internal static void BuildSoundLibrary()
    {
        const string folder = "Assets/ScriptableObjects/Resources", path = folder + "/SoundLibrary.asset";
        if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets/ScriptableObjects", "Resources");
        var library = AssetDatabase.LoadAssetAtPath<SoundLibrary>(path);
        if (library == null)
        {
            library = ScriptableObject.CreateInstance<SoundLibrary>();
            AssetDatabase.CreateAsset(library, path);
        }
        library.AddMissingEntries();
        EditorUtility.SetDirty(library);
    }

    // ------------------------------------------------------------------ Test scenes

    [MenuItem("Tools/Jedi/Phase 3/2 Test Scenes")]
    public static void BuildTestScenes()
    {
        BuildBossScene();
        BuildEnemyScene(); // last, so it's the one left open
    }

    static Transform NewLevel(string tiles, string background, float length, int chips)
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        TileSet = tiles;
        LevelLength = length;
        var light = new GameObject("Global Light 2D").AddComponent<Light2D>();
        light.lightType = Light2D.LightType.Global;
        LightAllSortingLayers(light);
        var level = new GameObject("LevelSettings").AddComponent<LevelSettings>();
        Set(level, "blasterUnlocked", true);
        Set(level, "doubleJumpUnlocked", true);
        Set(level, "memoryChipsRequired", chips);
        string bg = Art + "backgrounds/" + background + "/" + background + "_";
        Backdrop("Sky", bg + "sky.png", 0);
        Backdrop("Far", bg + "far.png", 1);
        Backdrop("Mid", bg + "mid.png", 2);
        return new GameObject("Geometry").transform;
    }

    static void PlayerCameraHud(float playerX, float length)
    {
        GameObject player = Place("Player/Player", new Vector3(playerX, 2f, 0f));
        var follow = Place("Core/GameCamera", new Vector3(10f, 5.6f, -10f)).GetComponent<CameraFollow2D>();
        Set(follow, "target", player.transform);
        Set(follow, "minBounds", Vector2.zero);
        Set(follow, "maxBounds", new Vector2(length, 14f));
        Place("UI/HUD", Vector3.zero);
        new GameObject("TestControls").AddComponent<Phase2TestControls>();
    }

    static void BuildEnemyScene()
    {
        Transform geometry = NewLevel("l1_alien_landing", "l1_alien_landing", 100f, 4);
        Block(geometry, "GroundA", 0, 0, 24, 2);
        Block(geometry, "GroundB", 27, 0, 33, 2);
        Block(geometry, "GroundC", 63, 0, 37, 2);
        Block(geometry, "WallLeft", -1, 0, 1, 14);
        Block(geometry, "WallRight", 100, 0, 1, 14);
        GameObject kill = Place("World/KillZone", new Vector3(50f, -4f, 0f));
        kill.GetComponent<BoxCollider2D>().size = new Vector2(110f, 2f);

        Place("World/ForceOrb", new Vector3(6f, 2.6f, 0f));
        Place("World/SaberBoost", new Vector3(8f, 2.6f, 0f));
        Place("World/Checkpoint", new Vector3(29f, 2f, 0f));
        Place("World/Spikes", new Vector3(35.5f, 2.5f, 0f));
        Place("World/Spikes", new Vector3(36.5f, 2.5f, 0f));
        Place("World/Checkpoint", new Vector3(65f, 2f, 0f));

        Place("Enemies/DroidMk1Melee", new Vector3(17f, 2f, 0f));
        Place("Enemies/DroidMk1Ranged", new Vector3(21.5f, 2f, 0f));
        Place("Enemies/DroidMk2Melee", new Vector3(44f, 2f, 0f));
        Place("Enemies/DroidMk2Ranged", new Vector3(52f, 2f, 0f));
        Place("Enemies/CloneMelee", new Vector3(78f, 2f, 0f));
        Place("Enemies/CloneRanged", new Vector3(90f, 2f, 0f));

        PlayerCameraHud(3f, 100f);
        EditorSceneManager.SaveScene(SceneManager.GetActiveScene(), Scenes + "Phase3_Enemies.unity");
    }

    static void BuildBossScene()
    {
        Transform geometry = NewLevel("l4_jedi_temple", "l4_jedi_temple", 30f, 0);
        Block(geometry, "Floor", 0, 0, 30, 2);
        Block(geometry, "WallLeft", -1, 0, 1, 14);
        Block(geometry, "WallRight", 30, 0, 1, 14);
        Place("Enemies/Vader", new Vector3(22f, 2f, 0f));
        PlayerCameraHud(6f, 30f);
        EditorSceneManager.SaveScene(SceneManager.GetActiveScene(), Scenes + "Phase3_Boss.unity");
    }
}
