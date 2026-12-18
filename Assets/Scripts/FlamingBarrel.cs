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
            trail = FallingScrapEffects.CreateTrail(transform, effectsMaterial, 1.2f, intensity, false, 0.7f);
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
            FallingScrapEffects.CreateImpact(point, Vector3.up, effectsMaterial, 4.5f, intensity);
        CoreUtils.Destroy(gameObject);
    }

    private void OnDestroy()
    {
        FallingScrapEffects.StopTrail(trail);
        trail = null;
        CoreUtils.Destroy(bounceMaterial);
    }
}
