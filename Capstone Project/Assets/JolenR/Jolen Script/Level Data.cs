using UnityEngine;

[CreateAssetMenu(fileName = "Jolen_Level_Data", menuName = "Jolen Game/Level Data")]
public class JolenLevelData : ScriptableObject
{
    [Header("Level Info")]
    public int levelNumber = 1;
    public string levelName = "Level 1";

    [Header("Target & Obstacle Rules")]
    public int targetCount = 3;
    public bool showObstacles = false; // False sa Level 1, True sa Level 2+
    public float timeLimitSeconds = 15f;

    [Header("Spacing Settings")]
    public float minDistanceBetweenTargets = 5.5f;
}