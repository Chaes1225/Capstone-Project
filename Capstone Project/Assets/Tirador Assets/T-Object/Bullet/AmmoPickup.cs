using UnityEngine;

public class AmmoPickup : MonoBehaviour
{
    [Header("Pickup Settings")]
    public AmmoData ammoType; // Drag the ScriptableObject you created here

    private void OnTriggerEnter(Collider other)
    {
        
        // When the player walks over this object
        if (other.CompareTag("Player"))
        {
            PlayerShoot shooter = other.GetComponent<PlayerShoot>();
            if (shooter != null)
            {
                // Load the ammo into the slingshot and destroy the item on the ground
                shooter.LoadAmmo(ammoType);
                Destroy(gameObject);
            }
        }
    }

    //private void OnCollisionEnter(Collision collision)
    //{
    //    if (collision.gameObject.CompareTag("Player"))
    //    { 
    //        PlayerShoot shooter = collision.GetComponent<PlayerShoot>();
    //        if (shooter != null)
    //        {
    //            // Load the ammo into the slingshot and destroy the item on the ground
    //            //shooter.LoadAmmo(ammoType);
    //            Destroy(gameObject);
    //        }
    //    }
    //}
}