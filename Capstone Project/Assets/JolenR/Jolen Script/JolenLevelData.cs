using UnityEngine;

public enum JolenWeightClass
{
    Normal,
    Heavy
}

// Shared tuning for the two weight classes (used by the shooter AND the target jolens)
public enum JolenWindSide
{
    Random,   // each round the wind blows left or right at random
    Left,
    Right
}

public enum JolenFrictionMode
{
    Random,
    Normal,
    HighFriction,
    LowFriction
}

public static class JolenWeightSettings
{
    public const float HeavyMassMultiplier = 2.5f;     // more momentum, harder knockback, resists being pushed
    public const float HeavyLaunchMultiplier = 0.75f;  // needs more power to reach the same speed
    public const float HeavyScaleMultiplier = 1.2f;    // visibly bigger
    public const float HeavyColorDarken = 0.65f;       // visibly darker

    public static float MassMultiplier(JolenWeightClass weight)
    {
        return weight == JolenWeightClass.Heavy ? HeavyMassMultiplier : 1f;
    }

    public static float LaunchMultiplier(JolenWeightClass weight)
    {
        return weight == JolenWeightClass.Heavy ? HeavyLaunchMultiplier : 1f;
    }

    public static float ScaleMultiplier(JolenWeightClass weight)
    {
        return weight == JolenWeightClass.Heavy ? HeavyScaleMultiplier : 1f;
    }

    public static Color DisplayColor(Color baseColor, JolenWeightClass weight)
    {
        if (weight != JolenWeightClass.Heavy) return baseColor;
        return new Color(baseColor.r * HeavyColorDarken, baseColor.g * HeavyColorDarken, baseColor.b * HeavyColorDarken, baseColor.a);
    }
}

[CreateAssetMenu(fileName = "Jolen_Level_Data", menuName = "Jolen Game/Level Data")]
public class JolenLevelData : ScriptableObject
{
    [Header("Level Info")]
    public int levelNumber = 1;
    public string levelName = "Level 1";

    [Header("Target Circle & Jolens")]
    public int targetCount = 3;
    [Tooltip("Radius of the ring on the ground. Jolens must leave it to count as knocked out")]
    public float circleRadius = 2.5f;
    [Tooltip("Minimum center-to-center gap between jolens inside the ring (smaller = tighter cluster)")]
    public float clusterSpacing = 1.2f;
    [Tooltip("How many of the target jolens are Heavy class")]
    public int heavyTargetCount = 0;

    [Header("Obstacle Rules")]
    public bool showObstacles = false;        // True sa Level 2+
    public bool enableMovingObstacles = false; // True lang sa Level 3-5!
    [Tooltip("Only used when 'Use Time Limit' is ticked on the GameManager. By default there is no time limit")]
    public float timeLimitSeconds = 15f;

    [Header("Ground Friction")]
    [Tooltip("Random = picks High or Low Friction at random. Normal / HighFriction / LowFriction = locks that surface for this level")]
    public JolenFrictionMode groundFrictionMode = JolenFrictionMode.Random;

    [Header("Wind")]
    [Tooltip("0 = no wind. Around 1 is light, 3 is strong")]
    public float windStrength = 0f;
    [Tooltip("The wind only blows to the left or to the right of the field")]
    public JolenWindSide windSide = JolenWindSide.Random;

    [Header("Player Jolens")]
    [Tooltip("How many jolens you start the round with")]
    public int startingJolens = 2;
    [Tooltip("How many of the starting jolens are Heavy. The rest are Light. With 2 jolens and 1 heavy you get one light and one heavy")]
    public int startingHeavyJolens = 1;
    [Tooltip("A shot that knocks nothing out of the circle (or leaves the arena) costs you that jolen. Level 1 never loses jolens")]
    public bool loseJolenOnMiss = true;

    [Header("Legacy (no longer used)")]
    public float minDistanceBetweenTargets = 5.5f;
    public bool randomizeWindDirection = true;
    public float fixedWindAngle = 0f;
    public float minDistanceFromShooter = 6f;
    public bool missAddsWeight = true;
}