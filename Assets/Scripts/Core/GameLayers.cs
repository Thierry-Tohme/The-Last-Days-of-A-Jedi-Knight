using UnityEngine;

/// <summary>Physics layer and sorting layer names. Must match Project Settings > Tags and Layers.</summary>
public static class GameLayers
{
    public const string GroundName = "Ground";
    public const string PlayerName = "Player";
    public const string EnemyName = "Enemy";
    public const string ProjectileName = "Projectile";

    public static int Ground => LayerMask.NameToLayer(GroundName);
    public static int Player => LayerMask.NameToLayer(PlayerName);
    public static int Enemy => LayerMask.NameToLayer(EnemyName);
    public static int Projectile => LayerMask.NameToLayer(ProjectileName);

    public static int GroundMask => LayerMask.GetMask(GroundName);
    public static int PlayerMask => LayerMask.GetMask(PlayerName);
    public static int EnemyMask => LayerMask.GetMask(EnemyName);

    /// <summary>Sorting layers, listed back to front.</summary>
    public static class Sorting
    {
        public const string Background = "Background";
        public const string Environment = "Environment";
        public const string Props = "Props";
        public const string Characters = "Characters";
        public const string Projectiles = "Projectiles";
        public const string VFX = "VFX";
        public const string Foreground = "Foreground";
    }
}
