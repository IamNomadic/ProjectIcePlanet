using UnityEngine;

[DisallowMultipleComponent]
public sealed class ScrapPhysicsFragment : MonoBehaviour, IDamageable
{
    private float remainingLife = 12f;
    private bool destroyed;

    public void Initialize(float speed, Vector3 impactPoint, Collider[] formerStructure)
    {
        Collider fragmentCollider = GetComponent<Collider>();
        if (fragmentCollider == null) fragmentCollider = gameObject.AddComponent<BoxCollider>();
        fragmentCollider.enabled = true;
        fragmentCollider.isTrigger = false;
        Rigidbody body = gameObject.AddComponent<Rigidbody>();
        body.mass = Mathf.Clamp(fragmentCollider.bounds.size.magnitude, 0.2f, 20f);
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        Vector3 away = (transform.position - impactPoint).normalized;
        body.linearVelocity = Vector3.down * Mathf.Min(speed * 0.4f, 10f) + away * 3f;
        body.angularVelocity = Random.onUnitSphere * 3f;
        foreach (Collider former in formerStructure)
            if (former != null && former != fragmentCollider)
                Physics.IgnoreCollision(fragmentCollider, former);
    }

    public void TakeDamage(int damage, IDamager damager)
    {
        if (damage <= 0 || destroyed) return;
        destroyed = true;
        foreach (Collider fragmentCollider in GetComponents<Collider>()) fragmentCollider.enabled = false;
        Destroy(gameObject);
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (collision.relativeVelocity.sqrMagnitude > 16f * 16f)
            TakeDamage(1, null);
    }

    private void Update()
    {
        remainingLife -= Time.deltaTime;
        if (remainingLife <= 0f) TakeDamage(1, null);
    }
}
