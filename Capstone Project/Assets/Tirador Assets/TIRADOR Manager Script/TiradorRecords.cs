using UnityEngine;

/// <summary>
/// Personal bests PER LEVEL, saved with PlayerPrefs (same pattern as TiradorUnlockedLevel).
///
/// GameManagerTirador submits a result in LevelComplete():
///   time      - seconds spent on the level (lower is better)
///   accuracy  - hits / shots as 0..1 (higher is better; 0 shots = not recorded)
///   score     - the combo points total (higher is better)
///
/// Only BETTER results overwrite an old record; a first win always records all three.
/// The getters return -1 when the level has no record yet (used by the level select
/// stars in Step 5 and the "New best!" report in Step 6).
/// </summary>
public static class TiradorRecords
{
    private const string HasKeyPrefix = "TiradorHasRecord_L";
    private const string TimeKeyPrefix = "TiradorBestTime_L";
    private const string AccKeyPrefix = "TiradorBestAcc_L";
    private const string ScoreKeyPrefix = "TiradorBestScore_L";

    /// <summary>True once the level has been won at least once (with record saving enabled).</summary>
    public static bool HasRecord(int level)
    {
        return level >= 0 && PlayerPrefs.GetInt(HasKeyPrefix + level, 0) == 1;
    }

    /// <summary>Best (fastest) time in seconds, or -1 if there is no record.</summary>
    public static float GetBestTime(int level)
    {
        return HasRecord(level) ? PlayerPrefs.GetFloat(TimeKeyPrefix + level, 0f) : -1f;
    }

    /// <summary>Best accuracy as 0..1 (e.g. 0.85 = 85%), or -1 if there is no record.</summary>
    public static float GetBestAccuracy(int level)
    {
        return HasRecord(level) ? PlayerPrefs.GetFloat(AccKeyPrefix + level, 0f) : -1f;
    }

    /// <summary>High score (combo points), or -1 if there is no record.</summary>
    public static int GetBestScore(int level)
    {
        return HasRecord(level) ? PlayerPrefs.GetInt(ScoreKeyPrefix + level, 0) : -1;
    }

    /// <summary>
    /// Saves a win result, keeping only what is better than the stored record.
    /// Returns true if anything was written; the out flags say WHICH records are new
    /// (the "New best!" report in Step 6 uses them).
    /// </summary>
    public static bool Submit(int level, float timeSeconds, float accuracy01, int score,
        out bool newTime, out bool newAccuracy, out bool newScore)
    {
        newTime = false;
        newAccuracy = false;
        newScore = false;

        if (level < 0) return false;

        bool firstWin = !HasRecord(level);
        bool changed = false;

        // Time: only record a sensible duration (a clock that never ran would be 0)
        if (timeSeconds > 0f && (firstWin || timeSeconds < GetBestTime(level)))
        {
            PlayerPrefs.SetFloat(TimeKeyPrefix + level, timeSeconds);
            newTime = true;
            changed = true;
        }

        // Accuracy: only when at least one shot was fired
        if (accuracy01 > 0f && (firstWin || accuracy01 > GetBestAccuracy(level)))
        {
            PlayerPrefs.SetFloat(AccKeyPrefix + level, accuracy01);
            newAccuracy = true;
            changed = true;
        }

        // Score
        if (score > 0 && (firstWin || score > GetBestScore(level)))
        {
            PlayerPrefs.SetInt(ScoreKeyPrefix + level, score);
            newScore = true;
            changed = true;
        }

        if (firstWin)
        {
            PlayerPrefs.SetInt(HasKeyPrefix + level, 1);
            changed = true;
        }

        if (changed) PlayerPrefs.Save();
        return changed;
    }

    /// <summary>Erases the records of one level (for a future "Reset records" settings button).</summary>
    public static void Clear(int level)
    {
        if (level < 0) return;
        PlayerPrefs.DeleteKey(HasKeyPrefix + level);
        PlayerPrefs.DeleteKey(TimeKeyPrefix + level);
        PlayerPrefs.DeleteKey(AccKeyPrefix + level);
        PlayerPrefs.DeleteKey(ScoreKeyPrefix + level);
        PlayerPrefs.Save();
    }
}
