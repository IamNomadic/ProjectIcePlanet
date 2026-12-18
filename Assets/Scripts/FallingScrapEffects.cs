using UnityEngine;
using System.Collections.Generic;

public static class FallingScrapEffects
{
    private static readonly Dictionary<(Color, Color, Color), Gradient> Gradients =
        new Dictionary<(Color, Color, Color), Gradient>();
    private static readonly Dictionary<(float, float), AnimationCurve> SizeCurves =
        new Dictionary<(float, float), AnimationCurve>();
    public static GameObject CreateTrail(Transform fragment, Material material, float scale, float intensity,
        bool large, float fragmentRadius)
    {
        GameObject trail = new GameObject("Fire and smoke trail");
        trail.transform.position = fragment.position;

        ParticleSystem fire = CreateSystem("Fire", trail.transform, material, true, 250);
        ParticleSystem.MainModule fireMain = fire.main;
        fireMain.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.75f);
        float flameScale = large ? scale * 2.2f : scale;
        fireMain.startSize = new ParticleSystem.MinMaxCurve(0.45f * flameScale, 1.1f * flameScale);
        fireMain.startSpeed = 0f;
        fireMain.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.72f, 0.15f), new Color(1f, 0.3f, 0.02f));
        SetColorOverLifetime(fire, new Color(1f, 0.85f, 0.25f, 0.95f),
            new Color(1f, 0.25f, 0.01f, 0.75f), new Color(0.3f, 0.03f, 0.01f, 0f));
        SetEmission(fire, (large ? 85f : 45f) * intensity, 0);
        SetVelocity(fire, 1f, 4f, 0.8f);
        SetSphere(fire, 0.3f * flameScale);

        ParticleSystem smoke = CreateSystem("Smoke", trail.transform, material, true, 200);
        ParticleSystem.MainModule smokeMain = smoke.main;
        smokeMain.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.1f);
        smokeMain.startSize = new ParticleSystem.MinMaxCurve(0.65f * scale, 1.2f * scale);
        smokeMain.startSpeed = 0f;
        smokeMain.startColor = Color.white;
        SetColorOverLifetime(smoke, new Color(0.19f, 0.18f, 0.17f, 0.55f),
            new Color(0.13f, 0.14f, 0.15f, 0.35f), new Color(0.22f, 0.23f, 0.24f, 0f));
        SetSizeOverLifetime(smoke, 1f, 2.2f);
        SetEmission(smoke, 18f * intensity, 0);
        SetVelocity(smoke, 1.5f, 4f, 1f);
        SetSphere(smoke, 0.25f * scale);

        fire.Play();
        smoke.Play();
        if (large)
            CreateCompressionFire(trail.transform, fragment.position, material, scale, intensity, fragmentRadius);
        return trail;
    }

    public static GameObject CreateAssemblyTrail(Transform fragment, Material material, Vector3[] centers,
        Vector3 halfExtents, float intensity)
    {
        GameObject trail = new GameObject("Fire and smoke trail");
        trail.transform.SetPositionAndRotation(fragment.position, fragment.rotation);
        float cellSize = 2f * Mathf.Max(halfExtents.x, halfExtents.y, halfExtents.z);
        float cellIntensity = intensity / Mathf.Sqrt(centers.Length);
        Vector3 compressionOffset = Quaternion.Inverse(fragment.rotation) * Vector3.down * (cellSize * 0.35f);
        foreach (Vector3 center in centers)
        {
            GameObject cell = CreateTrail(fragment, material, cellSize * 0.75f, cellIntensity, true, cellSize * 0.5f);
            cell.name = "Assembly fire";
            cell.transform.SetParent(trail.transform, false);
            cell.transform.localPosition = center;
            cell.transform.Find("Compression fire").localPosition = compressionOffset;
        }
        return trail;
    }

    private static void CreateCompressionFire(Transform trail, Vector3 fragmentPosition, Material material,
        float scale, float intensity, float fragmentRadius)
    {
        ParticleSystem compression = CreateSystem("Compression fire", trail, material, true, 180);
        compression.transform.position = fragmentPosition + Vector3.down * (fragmentRadius * 0.7f);
        ParticleSystem.MainModule main = compression.main;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.5f);
        main.startSize = new ParticleSystem.MinMaxCurve(1.4f * scale, 2.4f * scale);
        main.startSpeed = 0f;
        main.startColor = Color.white;
        SetSphere(compression, 0.55f * scale);
        SetEmission(compression, 100f * intensity, 0);
        SetColorOverLifetime(compression, new Color(1f, 0.92f, 0.55f, 0.8f),
            new Color(1f, 0.42f, 0.04f, 0.7f), new Color(0.7f, 0.08f, 0.01f, 0f));
        SetSizeOverLifetime(compression, 0.8f, 1.15f);
        compression.Play();
    }

    public static void StopTrail(GameObject trail)
    {
        if (trail == null)
            return;

        trail.transform.SetParent(null, true);
        foreach (ParticleSystem system in trail.GetComponentsInChildren<ParticleSystem>())
            system.Stop(false, ParticleSystemStopBehavior.StopEmitting);
        Object.Destroy(trail, 2.5f);
    }

    public static GameObject CreateImpact(Vector3 position, Vector3 normal, Material material, float scale, float intensity)
    {
        GameObject effect = new GameObject("Scrap impact explosion");
        effect.transform.SetPositionAndRotation(position + normal * 0.05f, Quaternion.LookRotation(normal));

        ParticleSystem fire = CreateSystem("Explosion fire", effect.transform, material, false, 150);
        ParticleSystem.MainModule fireMain = fire.main;
        fireMain.startLifetime = new ParticleSystem.MinMaxCurve(0.3f, 0.7f);
        fireMain.startSize = new ParticleSystem.MinMaxCurve(0.7f * scale, 1.5f * scale);
        fireMain.startSpeed = new ParticleSystem.MinMaxCurve(2f * scale, 6f * scale);
        fireMain.startColor = Color.white;
        SetColorOverLifetime(fire, new Color(1f, 0.9f, 0.45f, 1f),
            new Color(1f, 0.35f, 0.02f, 0.9f), new Color(0.4f, 0.04f, 0.01f, 0f));
        SetSizeOverLifetime(fire, 0.7f, 1.5f);
        SetEmission(fire, 0f, Mathf.RoundToInt(24f * intensity));
        SetHemisphere(fire);

        ParticleSystem smoke = CreateSystem("Explosion smoke", effect.transform, material, false, 100);
        ParticleSystem.MainModule smokeMain = smoke.main;
        smokeMain.startLifetime = new ParticleSystem.MinMaxCurve(1f, 2f);
        smokeMain.startSize = new ParticleSystem.MinMaxCurve(0.8f * scale, 1.5f * scale);
        smokeMain.startSpeed = new ParticleSystem.MinMaxCurve(1f * scale, 3f * scale);
        smokeMain.startColor = Color.white;
        SetColorOverLifetime(smoke, new Color(0.25f, 0.2f, 0.17f, 0.65f),
            new Color(0.13f, 0.13f, 0.13f, 0.5f), new Color(0.2f, 0.2f, 0.2f, 0f));
        SetSizeOverLifetime(smoke, 0.8f, 2f);
        SetEmission(smoke, 0f, Mathf.RoundToInt(14f * intensity));
        SetHemisphere(smoke);

        ParticleSystem sparks = CreateSystem("Impact sparks", effect.transform, material, false, 100);
        ParticleSystem.MainModule sparksMain = sparks.main;
        sparksMain.startLifetime = new ParticleSystem.MinMaxCurve(0.3f, 0.8f);
        sparksMain.startSize = new ParticleSystem.MinMaxCurve(0.08f * scale, 0.18f * scale);
        sparksMain.startSpeed = new ParticleSystem.MinMaxCurve(5f * scale, 12f * scale);
        sparksMain.startColor = new Color(1f, 0.75f, 0.2f, 1f);
        sparksMain.gravityModifier = 1f;
        SetColorOverLifetime(sparks, Color.white, new Color(1f, 0.35f, 0.02f, 1f), new Color(0.6f, 0.05f, 0f, 0f));
        SetEmission(sparks, 0f, Mathf.RoundToInt(20f * intensity));
        SetHemisphere(sparks);

        fire.Play();
        smoke.Play();
        sparks.Play();
        Object.Destroy(effect, 2.5f);
        return effect;
    }

    public static void CreateAssemblyImpact(Vector3 position, Vector3 normal, Vector3 impactCenter,
        Quaternion rotation, Vector3[] centers, Vector3 halfExtents, Material material, float intensity)
    {
        GameObject effect = new GameObject("Scrap impact explosion");
        effect.transform.position = position;
        float scale = 3f * Mathf.Max(halfExtents.x, halfExtents.y, halfExtents.z);
        float cellIntensity = intensity / Mathf.Sqrt(centers.Length);
        foreach (Vector3 center in centers)
        {
            Vector3 cellCenter = impactCenter + rotation * center;
            Vector3 projected = cellCenter - normal * Vector3.Dot(cellCenter - position, normal);
            GameObject burst = CreateImpact(projected, normal, material, scale, cellIntensity);
            burst.name = "Assembly impact";
            burst.transform.SetParent(effect.transform, true);
        }
        Object.Destroy(effect, 2.5f);
    }

    private static ParticleSystem CreateSystem(string name, Transform parent, Material material, bool loop, int maxParticles)
    {
        GameObject obj = new GameObject(name);
        obj.transform.SetParent(parent, false);
        ParticleSystem system = obj.AddComponent<ParticleSystem>();
        system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ParticleSystem.MainModule main = system.main;
        main.playOnAwake = false;
        main.loop = loop;
        main.duration = loop ? 5f : 1f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Shape;
        main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
        main.maxParticles = maxParticles;
        ParticleSystemRenderer renderer = obj.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        return system;
    }

    private static void SetEmission(ParticleSystem system, float rate, int burstCount)
    {
        ParticleSystem.EmissionModule emission = system.emission;
        emission.rateOverTime = rate;
        if (burstCount > 0)
        {
            emission.burstCount = 1;
            emission.SetBurst(0, new ParticleSystem.Burst(0f, (short)burstCount));
        }
    }

    private static void SetSphere(ParticleSystem system, float radius)
    {
        ParticleSystem.ShapeModule shape = system.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = radius;
    }

    private static void SetHemisphere(ParticleSystem system)
    {
        ParticleSystem.ShapeModule shape = system.shape;
        shape.shapeType = ParticleSystemShapeType.Hemisphere;
        shape.radius = 0.1f;
    }

    private static void SetVelocity(ParticleSystem system, float minUp, float maxUp, float spread)
    {
        ParticleSystem.VelocityOverLifetimeModule velocity = system.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.World;
        velocity.x = new ParticleSystem.MinMaxCurve(-spread, spread);
        velocity.y = new ParticleSystem.MinMaxCurve(minUp, maxUp);
        velocity.z = new ParticleSystem.MinMaxCurve(-spread, spread);
    }

    private static void SetSizeOverLifetime(ParticleSystem system, float start, float end)
    {
        ParticleSystem.SizeOverLifetimeModule size = system.sizeOverLifetime;
        size.enabled = true;
        var key = (start, end);
        if (!SizeCurves.TryGetValue(key, out AnimationCurve curve))
        {
            curve = AnimationCurve.Linear(0f, start, 1f, end);
            SizeCurves.Add(key, curve);
        }
        size.size = new ParticleSystem.MinMaxCurve(1f, curve);
    }

    private static void SetColorOverLifetime(ParticleSystem system, Color start, Color middle, Color end)
    {
        var key = (start, middle, end);
        if (!Gradients.TryGetValue(key, out Gradient gradient))
        {
            gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(start, 0f), new GradientColorKey(middle, 0.45f), new GradientColorKey(end, 1f) },
                new[] { new GradientAlphaKey(start.a, 0f), new GradientAlphaKey(middle.a, 0.45f), new GradientAlphaKey(end.a, 1f) });
            Gradients.Add(key, gradient);
        }
        ParticleSystem.ColorOverLifetimeModule color = system.colorOverLifetime;
        color.enabled = true;
        color.color = gradient;
    }
}
