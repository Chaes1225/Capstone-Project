using UnityEngine;

[CreateAssetMenu(fileName = "New Ammo", menuName = "Tirador/Ammo Type")]
public class AmmoData : ScriptableObject
{
    public string ammoName = "Pebble";
    public GameObject ammoPrefab; // The physical prefab to spawn when shot
    public float mass = 1f;       // Determines how heavy it is

    public Sprite Icon;
}