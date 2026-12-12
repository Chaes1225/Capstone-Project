using UnityEngine;

/// <summary>
/// One place for how the game writes weights and energy, so every label (ammo panel, rocks on the ground,
/// wind panel, lesson cards, armored targets) shows the same real-world style text.
/// A slingshot stone weighs grams, not kilograms, and its energy is a few joules.
/// </summary>
public static class PhysicsText
{
    /// <summary>0.03 -> "30 g", 1.5 -> "1.5 kg".</summary>
    public static string Mass(float kg)
    {
        if (kg < 1f) return Mathf.RoundToInt(kg * 1000f) + " g";
        return kg.ToString("0.0") + " kg";
    }

    /// <summary>Always grams, for the ammo icon label: 0.03 -> "30 g". A broken value shows "? g" instead of NaN.</summary>
    public static string Grams(float kg)
    {
        if (float.IsNaN(kg) || float.IsInfinity(kg)) return "? g";
        return Mathf.RoundToInt(kg * 1000f) + " g";
    }

    /// <summary>Joules with one decimal for small values: 4.5 -> "4.5 J", 12 -> "12 J".</summary>
    public static string Energy(float joules)
    {
        if (joules < 10f) return joules.ToString("0.0") + " J";
        return Mathf.RoundToInt(joules) + " J";
    }
}