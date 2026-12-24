using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

[RequireComponent(typeof(Rigidbody))]
public sealed class FlamingBarrel : MonoBehaviour, IDamageable, IDamager
{
    private const float ExplosionRadius = 10f;
    private Rigidbody body;
    private PhysicsMaterial bounceMaterial;
    private Material effectsMaterial;
    private GameObject trail;
    private GameObject groundFire;
    private Collider groundSurface;
    private float intensity;
    private float fallSpeed;
    private float fuse;
    private float age;
    private float despawnHeight;
    private bool explodeOnImpact;
    private bool willExplode;
    private bool armed;
    private bool exploded;

    public void Initialize(bool impactExplosion, float fuseSeconds, float speed, Material fireMaterial,
        float effectsIntensity, float minimumHeight, bool canExplode = true)
    {
        Collider barrelCollider = GetComponent<Collider>();
        if (barrelCollider == null)
        {
            Debug.LogError("A flaming barrel requires a collider.", this);
            enabled = false;
            return;
        }
        explodeOnImpact = impactExplosion;
        willExplode = canExplode;
        fuse = Mathf.Max(0.1f, fuseSeconds);
        fallSpeed = Mathf.Max(0.1f, speed);
        despawnHeight = minimumHeight;
        effectsMaterial = fireMaterial;
        intensity = Mathf.Clamp(effectsIntensity, 0.1f, 3f);
        bounceMaterial = new PhysicsMaterial("Barrel bounce")
        {
            bounciness = 0.08f,
            dynamicFriction = 0.2f,
            staticFriction = 0.35f,
            bounceCombine = PhysicsMaterialCombine.Minimum
        };
        barrelCollider.sharedMaterial = bounceMaterial;
        barrelCollider.isTrigger = false;
        body = GetComponent<Rigidbody>();
        body.mass = 4f;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        body.linearVelocity = Vector3.down * fallSpeed;
        body.angularVelocity = Random.onUnitSphere * 5f;
        if (effectsMaterial != null)
        {
            trail = FallingScrapEffects.CreateTrail(transform, effectsMaterial, 1.2f, intensity, false, 0.7f);
            FallingScrapEffects.ApplyChemicalStyle(trail);
            CreateOoze();
        }
    }

    private void FixedUpdate()
    {
        if (!armed && body != null && body.linearVelocity.y < -fallSpeed)
        {
            Vector3 velocity = body.linearVelocity;
            velocity.y = -fallSpeed;
            body.linearVelocity = velocity;
        }
    }

    private void Update()
    {
        AdvanceTime(Time.deltaTime);
        if (trail != null) trail.transform.position = transform.position;
        if (groundFire != null)
        {
            Ray ray = new Ray(transform.position + Vector3.up * 2f, Vector3.down);
            if (groundSurface != null && groundSurface.Raycast(ray, out RaycastHit hit, 4f))
                groundFire.transform.SetPositionAndRotation(hit.point + hit.normal * 0.04f,
                    Quaternion.FromToRotation(Vector3.up, hit.normal));
            else
            {
                FallingScrapEffects.StopTrail(groundFire);
                groundFire = null;
            }
        }
    }

    private void AdvanceTime(float deltaTime)
    {
        if (exploded) return;
        age += deltaTime;
        if (age >= 45f || transform.position.y < despawnHeight)
        {
            CoreUtils.Destroy(gameObject);
            return;
        }
        if (!armed || !willExplode) return;
        fuse -= deltaTime;
        if (fuse <= 0f) Explode();
    }

    private void OnCollisionEnter(Collision collision)
    {
        HitSurface();
        if (exploded) return;
        for (int index = 0; index < collision.contactCount; index++)
        {
            ContactPoint contact = collision.GetContact(index);
            if (contact.normal.y <= 0.25f) continue;
            StartGroundFire(contact.point, contact.normal, collision.collider);
            break;
        }
    }

    private void StartGroundFire(Vector3 point, Vector3 normal, Collider surface)
    {
        if (exploded || effectsMaterial == null) return;
        groundSurface = surface;
        if (groundFire != null) return;
        FallingScrapEffects.StopTrail(trail);
        trail = null;
        groundFire = FallingScrapEffects.CreateGroundFire(point, normal, effectsMaterial, intensity);
        FallingScrapEffects.ApplyChemicalStyle(groundFire);
        CreateOozePuddle();
    }

    private void HitSurface()
    {
        if (armed || exploded) return;
        armed = true;
        if (explodeOnImpact) Explode();
    }

    public void TakeDamage(int damage, IDamager damager)
    {
        if (damage > 0) Explode();
    }

    private void Explode()
    {
        if (exploded || !willExplode) return;
        exploded = true;
        Vector3 point = transform.position;
        foreach (Collider own in GetComponentsInChildren<Collider>()) own.enabled = false;
        Physics.SyncTransforms();
        var players = new HashSet<PlayerStats>();
        var targets = new HashSet<IDamageable>();
        var bodies = new HashSet<Rigidbody>();
        foreach (Collider target in Physics.OverlapSphere(point, ExplosionRadius, Physics.AllLayers, QueryTriggerInteraction.Collide))
        {
            if (target == null || target.transform.IsChildOf(transform)) continue;
            PlayerStats player = target.GetComponentInParent<PlayerStats>();
            IDamageable damageable = target.GetComponentInParent<IDamageable>();
            Rigidbody affected = target.attachedRigidbody;
            if (affected != null && !affected.isKinematic && bodies.Add(affected))
                affected.AddExplosionForce(18f, point, ExplosionRadius, 1f, ForceMode.Impulse);
            if (player != null && players.Add(player)) player.TakeDamage(2);
            if (damageable != null && targets.Add(damageable)) damageable.TakeDamage(2, this);
        }
        if (effectsMaterial != null)
            FallingScrapEffects.ApplyChemicalStyle(
                FallingScrapEffects.CreateImpact(point, Vector3.up, effectsMaterial, 4.5f, intensity));
        CoreUtils.Destroy(gameObject);
    }

    private void CreateOoze()
    {
        Material ooze = Resources.Load<Material>("ChemicalOoze");
        if (ooze == null || !ooze.shader.isSupported)
            throw new System.InvalidOperationException("The chemical ooze material is missing or unsupported.");
        GameObject leak = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        leak.name = "Chemical ooze leak";
        leak.transform.SetParent(transform, false);
        leak.transform.localPosition = new Vector3(0f, 0.35f, -0.48f);
        leak.transform.localScale = new Vector3(0.22f, 0.75f, 0.08f);
        Collider collider = leak.GetComponent<Collider>();
        collider.enabled = false;
        CoreUtils.Destroy(collider);
        leak.GetComponent<Renderer>().sharedMaterial = ooze;
    }

    private void CreateOozePuddle()
    {
        GameObject puddle = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        puddle.name = "Chemical ooze puddle";
        puddle.transform.SetParent(groundFire.transform, false);
        puddle.transform.localPosition = Vector3.up * 0.015f;
        puddle.transform.localScale = new Vector3(1.6f, 0.012f, 1.3f);
        Collider collider = puddle.GetComponent<Collider>();
        collider.enabled = false;
        CoreUtils.Destroy(collider);
        puddle.GetComponent<Renderer>().sharedMaterial = Resources.Load<Material>("ChemicalOoze");
    }
    private void OnDestroy()
    {
        FallingScrapEffects.StopTrail(trail);
        trail = null;
        FallingScrapEffects.StopTrail(groundFire);
        groundFire = null;
        CoreUtils.Destroy(bounceMaterial);
    }
}
