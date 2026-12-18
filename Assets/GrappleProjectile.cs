using UnityEngine;

public class GrappleProjectile : MonoBehaviour
{
    private GrapplingGun gun;
    private Rigidbody rb;
    private bool hasHit = false;
    private LayerMask grappleLayer; // The allowed layers

    public void Initialize(GrapplingGun owner, float shootForce, LayerMask layerMask)
    {
        gun = owner;
        grappleLayer = layerMask; // Receive the mask from the gun
        rb = GetComponent<Rigidbody>();
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        rb.AddForce(transform.forward * shootForce, ForceMode.Impulse);
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (hasHit) return;

        // --- LAYER DETECTION ---
        // Bitwise check: Is the layer of the hit object inside our grappleLayer mask?
        if ((grappleLayer.value & (1 << collision.gameObject.layer)) == 0)
        {
            // If NOT in the mask, ignore this hit (do not stick)
            return;
        }

        // Stick to the surface
        hasHit = true;
        rb.isKinematic = true;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;

        transform.SetParent(collision.transform);

        gun.StartSwing(transform.position);
    }
}