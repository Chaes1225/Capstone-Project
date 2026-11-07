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

        // If the slingshot is full (or the ammo is invalid), leave the pickup on the ground
        // and do NOT touch the HUD, so the icons always match the real ammo.
        if (!shooter.LoadAmmo(ammoType)) return;

        collected = true;

        // The icon comes from the same AmmoData that gets fired, so they can never disagree.
        Sprite icon = ammoType.Icon;

        // Fallback for older pickups that only have an icon on RockItem
        if (icon == null)
        {
            RockItem rock = GetComponent<RockItem>();
            if (rock != null) icon = rock.rockIcon2D;
        }

        if (icon == null)
        {
            Debug.LogWarning("[AmmoPickup] '" + ammoType.ammoName + "' has no Icon assigned on its AmmoData. The HUD slot will be blank.", this);
        }

        if (AmmoHUDManager.Instance != null)
        {
            AmmoHUDManager.Instance.AddAmmoIcon(icon);
        }

        Destroy(gameObject);
    }
}