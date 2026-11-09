using UnityEngine;

public class AmmoPickup : MonoBehaviour
{
    [Header("Pickup Settings")]
    public AmmoData ammoType; // Drag the ScriptableObject you created here

    private bool collected = false;

    private void OnTriggerEnter(Collider other)
    {
        if (collected) return;
        if (!other.CompareTag("Player")) return;

        PlayerShoot shooter = other.GetComponent<PlayerShoot>();
        if (shooter == null) return;

        // Fallback icon for older pickups that only have an icon on RockItem.
        // The icon normally comes from the AmmoData itself, so it always matches the rock that gets fired.
        Sprite fallbackIcon = null;
        RockItem rock = GetComponent<RockItem>();
        if (rock != null) fallbackIcon = rock.rockIcon2D;

        // If the slingshot is full (or the ammo is invalid), leave the pickup on the ground.
        // PlayerShoot adds the HUD icon itself when it accepts the rock, so the HUD always matches the real ammo.
        if (!shooter.LoadAmmo(ammoType, fallbackIcon)) return;

        collected = true;
        Destroy(gameObject);
    }
}