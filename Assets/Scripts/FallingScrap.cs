using System.Collections.Generic;
using UnityEngine;
using Unity.Profiling;

public class FallingScrap : MonoBehaviour
{
    public enum ScrapSize
    {
        Small = 0,
        Medium = 1,
        Large = 2,
        Giant = 3,
        ShipAssembly = 4,
        ShipWreck = 5
    }

    private ScrapSize size;
    private Vector3 halfExtents;
    private float fallSpeed;
    private Vector3 angularVelocity;
    private int damage;
    private bool impacted;
    private Material effectsMaterial;
    private GameObject trail;
    private float effectsScale;
    private float effectsIntensity;
    private const float EmbedDuration = 0.6f;
    private Vector3 embedStart;
    private Vector3 embedEnd;
    private float embedElapsed;
    private bool embedding;
    private bool penetrating;
    private Terrain impactTerrain;
    private Vector3 terrainImpactPoint;
    private Vector3 terrainImpactNormal;
    private Vector3 penetrationEnd;
    private float despawnHeight = float.NegativeInfinity;
    private Vector3[] collisionCenters;
    private Vector3 collisionHalfExtents;
    private float collisionPadding;
    private Transform structure;
    private bool searchedForStructure;
    private static readonly ProfilerMarker CollisionMarker = new ProfilerMarker("Scrap.CollisionQueries");
    [Tooltip("Chance for a detached piece of metal to become destructible physical debris instead of fading.")]
    [SerializeField, Range(0f, 1f)] private float physicsFragmentChance = 0.35f;
    private float nextScrapImpactAt;
    private readonly Dictionary<Collider, int> partDamage = new Dictionary<Collider, int>();
    private Collider[] overlapBuffer = new Collider[16];
    private Collider[] partOverlapBuffer = new Collider[16];
    private RaycastHit[] castBuffer = new RaycastHit[16];
    private RaycastHit[] partCastBuffer = new RaycastHit[16];
    private readonly Dictionary<Collider, Vector3> preciseOverlaps = new Dictionary<Collider, Vector3>(32);
    private readonly Dictionary<Collider, RaycastHit> preciseHits = new Dictionary<Collider, RaycastHit>(32);
    private Collider[] cachedParts;
    private readonly HashSet<Collider> ownedParts = new HashSet<Collider>();
    private bool partCacheDirty = true;
    private readonly List<(Collider part, Vector3 point, Vector3 normal)> damageSites =
        new List<(Collider, Vector3, Vector3)>();
    private bool IsAssembly => size == ScrapSize.ShipAssembly || size == ScrapSize.ShipWreck;
    private bool IsHeavy => size == ScrapSize.Large || size == ScrapSize.Giant || IsAssembly;

    public bool PlaceEmbedded(Vector3 surfacePoint, float exposedRatio = 0.35f, Terrain ground = null)
    {
        if (ground != null)
        {
            if (!ScrapImpactTerrain.CreateCraterAcrossTerrains(surfacePoint, CraterRadius, CraterDepth)) return false;
            surfacePoint.y = ScrapImpactTerrain.SurfaceHeight(surfacePoint, ground);
        }
        impacted = true;
        embedding = false;
        penetrating = false;
        FallingScrapEffects.StopTrail(trail);
        trail = null;
        float extent = VerticalExtent(transform.rotation);
        transform.position = surfacePoint + Vector3.up * (extent * (Mathf.Clamp01(exposedRatio) * 2f - 1f));
        MakeEmbeddedSolid();
        return true;
    }

    private bool IsNarrowFragment => IsHeavy && !IsAssembly &&
        Mathf.Min(halfExtents.x, halfExtents.y, halfExtents.z) <
        Mathf.Max(halfExtents.x, halfExtents.y, halfExtents.z) * 0.2f;
    private float CraterRadius => (size == ScrapSize.ShipWreck ? 44f : size == ScrapSize.ShipAssembly ? 22f :
        size == ScrapSize.Giant ? 15f : size == ScrapSize.Large ? 9f : 1.2f) * (IsNarrowFragment ? 0.35f : 1f);
    private float CraterDepth => (size == ScrapSize.ShipWreck ? 4f : size == ScrapSize.ShipAssembly ? 2.5f :
        size == ScrapSize.Giant ? 3f : size == ScrapSize.Large ? 2f : 0.35f) * (IsNarrowFragment ? 0.5f : 1f);

    public void ApplyInitialDamage(float missingFraction)
    {
        Transform parts = Structure;
        if (!IsAssembly || parts == null) return;
        Collider[] modules = GetStructureParts();
        int count = Mathf.Clamp(Mathf.RoundToInt(modules.Length * Mathf.Clamp01(missingFraction)), 0,
            Mathf.Max(0, modules.Length - 1));
        if (count == 0) return;
        List<int>[] connections = GetModuleConnections(modules, out Bounds[] bounds);
        var sides = new List<int>[6];
        for (int i = 0; i < sides.Length; i++) sides[i] = new List<int>();
        for (int i = 0; i < modules.Length; i++)
        {
            if (modules[i].name != "Panel" || modules[i].transform.parent != parts) continue;
            Vector3 span = bounds[i].size;
            int axis = span.x <= span.y && span.x <= span.z ? 0 : span.y <= span.z ? 1 : 2;
            sides[axis * 2 + (bounds[i].center[axis] >= 0f ? 1 : 0)].Add(i);
        }
        var availableSides = new List<int>();
        for (int i = 0; i < sides.Length; i++)
            if (sides[i].Count > 0) availableSides.Add(i);
        int regions = Mathf.Min(3, count, Mathf.Max(1, availableSides.Count));
        var origins = new Vector3[regions];
        var corners = new Vector3[regions];
        var frontiers = new HashSet<int>[regions];
        var removed = new bool[modules.Length];
        int removedCount = 0;
        for (int region = 0; region < regions; region++)
        {
            int seed;
            if (availableSides.Count > 0)
            {
                int choice = Random.Range(0, availableSides.Count);
                List<int> side = sides[availableSides[choice]];
                Vector3 corner = new Vector3(Random.value < 0.5f ? -halfExtents.x : halfExtents.x,
                    Random.value < 0.5f ? -halfExtents.y : halfExtents.y,
                    Random.value < 0.5f ? -halfExtents.z : halfExtents.z);
                seed = side[0];
                float nearest = float.PositiveInfinity;
                foreach (int candidate in side)
                {
                    float distance = (bounds[candidate].center - corner).sqrMagnitude;
                    if (distance >= nearest) continue;
                    seed = candidate;
                    nearest = distance;
                }
                corners[region] = corner;
                availableSides.RemoveAt(choice);
            }
            else
            {
                seed = Random.Range(0, modules.Length);
                corners[region] = bounds[seed].center;
            }
            origins[region] = bounds[seed].center;
            frontiers[region] = new HashSet<int>(connections[seed]);
            removed[seed] = true;
            removedCount++;
        }
        float noise = Random.Range(0f, 1000f);
        while (removedCount < count)
        {
            bool grew = false;
            for (int region = 0; region < regions && removedCount < count; region++)
            {
                int next = -1;
                float best = float.PositiveInfinity;
                foreach (int i in frontiers[region])
                {
                    if (removed[i]) continue;
                    Vector3 point = bounds[i].center;
                    float roughness = Mathf.PerlinNoise(noise + point.x * 0.13f,
                        noise + point.y * 0.17f + point.z * 0.11f);
                    float score = ((point - origins[region]).sqrMagnitude +
                        (point - corners[region]).sqrMagnitude * 0.35f) * Mathf.Lerp(0.55f, 1.45f, roughness);
                    if (score >= best) continue;
                    next = i;
                    best = score;
                }
                if (next < 0) continue;
                removed[next] = true;
                removedCount++;
                grew = true;
                foreach (HashSet<int> frontier in frontiers) frontier.Remove(next);
                foreach (int neighbor in connections[next])
                    if (!removed[neighbor]) frontiers[region].Add(neighbor);
            }
            if (grew) continue;
            Debug.LogWarning($"Initial damage removed {removedCount} of {count} modules; the remaining structure is disconnected.", this);
            break;
        }
        RetainConnectedCore(connections, removed);
        damageSites.Clear();
        Vector3 scale = transform.lossyScale;
        for (int region = 0; region < Mathf.Min(2, regions); region++)
        {
            int nearest = -1;
            float distance = float.PositiveInfinity;
            for (int i = 0; i < modules.Length; i++)
            {
                if (removed[i]) continue;
                bool boundary = false;
                foreach (int neighbor in connections[i]) boundary |= removed[neighbor];
                if (!boundary) continue;
                float candidate = (bounds[i].center - origins[region]).sqrMagnitude;
                if (candidate >= distance) continue;
                nearest = i;
                distance = candidate;
            }
            if (nearest < 0) continue;
            Vector3 origin = transform.TransformPoint(new Vector3(origins[region].x / scale.x,
                origins[region].y / scale.y, origins[region].z / scale.z));
            Collider survivor = modules[nearest];
            Vector3 point = survivor.ClosestPoint(origin);
            Vector3 normal = (origin - point).normalized;
            damageSites.Add((survivor, point, normal.sqrMagnitude > 0.5f ? normal : Vector3.up));
            BurnPart(survivor, point, normal);
        }
        for (int i = 0; i < modules.Length; i++)
        {
            if (!removed[i]) continue;
            partDamage.Remove(modules[i]);
            GameObject module = modules[i].gameObject;
            module.SetActive(false);
            module.transform.SetParent(null, true);
            UnityEngine.Rendering.CoreUtils.Destroy(module);
        }
        partCacheDirty = true;
        GetComponent<ScrapRenderBatch>()?.Rebuild();
    }

    private Collider[] GetStructureParts()
    {
        if (partCacheDirty || cachedParts == null)
        {
            Transform parts = Structure;
            cachedParts = parts != null ? parts.GetComponentsInChildren<Collider>() : System.Array.Empty<Collider>();
            ownedParts.Clear();
            foreach (Collider part in cachedParts) ownedParts.Add(part);
            partCacheDirty = false;
        }
        return cachedParts;
    }

    private static int QueryOverlaps(Vector3 center, Vector3 extents, Quaternion rotation, ref Collider[] buffer,
        int layers = Physics.DefaultRaycastLayers)
    {
        System.Array.Clear(buffer, 0, buffer.Length);
        while (true)
        {
            int count = Physics.OverlapBoxNonAlloc(center, extents, buffer, rotation, layers, QueryTriggerInteraction.Collide);
            if (count < buffer.Length) return count;
            System.Array.Resize(ref buffer, checked(buffer.Length * 2));
        }
    }

    private static int QueryCasts(Vector3 center, Vector3 extents, Quaternion rotation, float distance, ref RaycastHit[] buffer)
    {
        System.Array.Clear(buffer, 0, buffer.Length);
        while (true)
        {
            int count = Physics.BoxCastNonAlloc(center, extents, Vector3.down, buffer, rotation, distance,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
            if (count < buffer.Length) return count;
            System.Array.Resize(ref buffer, checked(buffer.Length * 2));
        }
    }

    private static Bounds LocalBounds(Collider part)
    {
        if (part is BoxCollider box) return new Bounds(box.center, box.size);
        if (part is MeshCollider mesh) return mesh.sharedMesh.bounds;
        throw new System.InvalidOperationException($"Unsupported scrap collider: {part.GetType().Name}");
    }

    private List<int>[] GetModuleConnections(Collider[] modules, out Bounds[] bounds)
    {
        bounds = new Bounds[modules.Length];
        var connections = new List<int>[modules.Length];
        var indices = new Dictionary<Collider, int>();
        for (int i = 0; i < modules.Length; i++)
        {
            connections[i] = new List<int>();
            indices.Add(modules[i], i);
        }
        Physics.SyncTransforms();
        Vector3 scale = transform.lossyScale;
        Matrix4x4 toRoot = transform.worldToLocalMatrix;
        for (int i = 0; i < modules.Length; i++)
        {
            Collider module = modules[i];
            Bounds local = LocalBounds(module);
            Matrix4x4 matrix = toRoot * module.transform.localToWorldMatrix;
            bool first = true;
            for (int x = -1; x <= 1; x += 2)
            for (int y = -1; y <= 1; y += 2)
            for (int z = -1; z <= 1; z += 2)
            {
                Vector3 point = Vector3.Scale(matrix.MultiplyPoint3x4(local.center +
                    Vector3.Scale(local.size, new Vector3(x, y, z)) * 0.5f), scale);
                if (first) { bounds[i] = new Bounds(point, Vector3.zero); first = false; }
                else bounds[i].Encapsulate(point);
            }
            Vector3 extents = Vector3.Scale(local.size, module.transform.lossyScale) * 0.5f;
            extents = new Vector3(Mathf.Abs(extents.x), Mathf.Abs(extents.y), Mathf.Abs(extents.z)) + Vector3.one * 0.025f;
            int nearby = QueryOverlaps(module.transform.TransformPoint(local.center), extents,
                module.transform.rotation, ref partOverlapBuffer, Physics.AllLayers);
            for (int index = 0; index < nearby; index++)
            {
                Collider neighbor = partOverlapBuffer[index];
                if (!indices.TryGetValue(neighbor, out int other) || other <= i) continue;
                connections[i].Add(other);
                connections[other].Add(i);
            }
        }
        return connections;
    }

    private static void RetainConnectedCore(List<int>[] connections, bool[] removed)
    {
        var visited = new bool[removed.Length];
        var largest = new List<int>();
        for (int start = 0; start < removed.Length; start++)
        {
            if (removed[start] || visited[start]) continue;
            var component = new List<int> { start };
            visited[start] = true;
            for (int index = 0; index < component.Count; index++)
            {
                foreach (int neighbor in connections[component[index]])
                {
                    if (removed[neighbor] || visited[neighbor]) continue;
                    visited[neighbor] = true;
                    component.Add(neighbor);
                }
            }
            if (component.Count > largest.Count) largest = component;
        }
        for (int i = 0; i < removed.Length; i++) removed[i] = true;
        foreach (int index in largest) removed[index] = false;
    }

    private void MakeEmbeddedSolid()
    {
        ClearCollisionReferences();
        Transform parts = Structure;
        foreach (Collider rootCollider in GetComponents<Collider>())
        {
            rootCollider.enabled = parts == null;
            rootCollider.isTrigger = false;
        }
        if (parts != null)
            foreach (Collider childCollider in parts.GetComponentsInChildren<Collider>())
            {
                childCollider.isTrigger = false;
                childCollider.enabled = true;
            }
        gameObject.name = "Embedded ship debris";
    }

    public void Initialize(ScrapSize scrapSize, Vector3 dimensions, float speed, int mediumDamage,
        Vector3 spin = default)
    {
        size = scrapSize;
        halfExtents = dimensions * 0.5f;
        fallSpeed = Mathf.Max(0.1f, speed);
        damage = Mathf.Max(1, mediumDamage);
        angularVelocity = spin;
        searchedForStructure = false;
        partCacheDirty = true;
        GetStructureParts();
        collisionPadding = 0f;
        Transform parts = Structure;
        if (parts != null)
            foreach (Collider part in parts.GetComponentsInChildren<Collider>())
            {
                part.isTrigger = true;
                part.enabled = true;
                if (part.name == "Junction" && part is BoxCollider junction)
                {
                    Vector3 junctionSize = Vector3.Scale(junction.size, junction.transform.lossyScale);
                    collisionPadding = Mathf.Max(collisionPadding, Mathf.Max(junctionSize.x, junctionSize.y, junctionSize.z) * 0.5f);
                }
            }
    }

    public void InitializeEffects(Material material, float intensity)
    {
        InitializeDamageEffects(material, intensity);
        effectsScale = size == ScrapSize.ShipWreck ? 22f : size == ScrapSize.ShipAssembly ? 11f :
            size == ScrapSize.Giant ? 7.5f :
            size == ScrapSize.Large ? 4.4f :
            size == ScrapSize.Medium ? 1.2f : 0.55f;
        if (IsHeavy)
        {
            float smallest = Mathf.Min(halfExtents.x, halfExtents.y, halfExtents.z);
            float largest = Mathf.Max(halfExtents.x, halfExtents.y, halfExtents.z);
            effectsScale *= Mathf.Sqrt(smallest / Mathf.Max(largest, 0.0001f));
        }
        trail = IsAssembly && collisionCenters != null && collisionCenters.Length > 0
            ? FallingScrapEffects.CreateAssemblyTrail(transform, material, collisionCenters,
                collisionHalfExtents, effectsIntensity)
            : FallingScrapEffects.CreateTrail(transform, material, effectsScale, effectsIntensity,
                IsHeavy, VerticalExtent(transform.rotation));
    }

    public void InitializeDamageEffects(Material material, float intensity)
    {
        effectsMaterial = material;
        effectsIntensity = Mathf.Clamp(intensity, 0.1f, 3f);
        foreach (var site in damageSites)
            if (site.part != null) BurnPart(site.part, site.point, site.normal);
    }

    private void BurnPart(Collider part, Vector3 point, Vector3 normal)
    {
        Material scorched = Resources.Load<Material>("ScorchedScrap");
        if (scorched == null || !scorched.shader.isSupported)
            throw new System.InvalidOperationException("The scorched scrap material is missing or unsupported.");
        Renderer renderer = part.GetComponent<Renderer>();
        if (renderer != null) renderer.sharedMaterial = scorched;
        if (effectsMaterial != null && part.GetComponent<ScrapDamageBurn>() == null)
            part.gameObject.AddComponent<ScrapDamageBurn>().Initialize(point,
                normal.sqrMagnitude > 0.5f ? normal : Vector3.up, effectsMaterial, effectsIntensity);
    }

    public void SetDespawnHeight(float height)
    {
        despawnHeight = height;
    }

    public void SetCollisionBoxes(Vector3[] centers, Vector3 dimensions, float padding = 0f)
    {
        collisionCenters = centers;
        collisionHalfExtents = dimensions * 0.5f;
        collisionPadding = Mathf.Max(collisionPadding, padding);
    }

    private Transform Structure
    {
        get
        {
            if (structure == null && !searchedForStructure)
            {
                searchedForStructure = true;
                structure = transform.Find("Ship assembly");
                if (structure == null) structure = transform.Find("Hallway structure");
                if (structure == null) structure = transform.Find("Scrap structure");
            }
            return structure;
        }
    }

    private bool IsCollisionProxy(Collider collider)
    {
        return collider.transform == transform && Structure != null;
    }

    private void LateUpdate()
    {
        if (trail == null)
            return;
        trail.transform.position = transform.position;
        if (IsAssembly && collisionCenters != null && collisionCenters.Length > 0)
        {
            trail.transform.rotation = transform.rotation;
            Vector3 offset = Quaternion.Inverse(transform.rotation) * Vector3.down *
                             (Mathf.Max(collisionHalfExtents.x, collisionHalfExtents.y, collisionHalfExtents.z) * 0.7f);
            foreach (Transform cell in trail.transform)
            {
                Transform cellCompression = cell.Find("Compression fire");
                if (cellCompression != null)
                    cellCompression.localPosition = offset;
            }
            return;
        }
        Transform compression = trail.transform.Find("Compression fire");
        if (compression != null)
            compression.localPosition = Vector3.down * (VerticalExtent(transform.rotation) * 0.7f);
    }

    private float VerticalExtent(Quaternion rotation)
    {
        if (IsAssembly && collisionCenters != null && collisionCenters.Length > 0)
        {
            float cellExtent = Mathf.Abs((rotation * Vector3.right).y) * collisionHalfExtents.x
                               + Mathf.Abs((rotation * Vector3.up).y) * collisionHalfExtents.y
                               + Mathf.Abs((rotation * Vector3.forward).y) * collisionHalfExtents.z;
            float bottom = float.NegativeInfinity;
            foreach (Vector3 center in collisionCenters)
                bottom = Mathf.Max(bottom, cellExtent - (rotation * center).y);
            return bottom;
        }
        return Mathf.Abs((rotation * Vector3.right).y) * halfExtents.x
               + Mathf.Abs((rotation * Vector3.up).y) * halfExtents.y
               + Mathf.Abs((rotation * Vector3.forward).y) * halfExtents.z;
    }

    private void Update()
    {
        if (embedding)
            AdvanceEmbedding(Time.deltaTime);
    }

    private void AdvanceEmbedding(float deltaTime)
    {
        embedElapsed = Mathf.Min(embedElapsed + deltaTime, EmbedDuration);
        float progress = embedElapsed / EmbedDuration;
        float easedProgress = 1f - (1f - progress) * (1f - progress);
        transform.position = Vector3.Lerp(embedStart, embedEnd, easedProgress);
        if (embedElapsed >= EmbedDuration)
            embedding = false;
    }

    private void FixedUpdate()
    {
        if (penetrating)
        {
            AdvancePenetration(Time.fixedDeltaTime);
            return;
        }
        if (impacted)
            return;
        if (transform.position.y < despawnHeight)
        {
            DestroyPiece();
            return;
        }
        using var collisionSample = CollisionMarker.Auto();
        transform.rotation = Quaternion.Euler(angularVelocity * Time.fixedDeltaTime) * transform.rotation;
        Vector3 position = transform.position;
        Quaternion rotation = transform.rotation;
        Collider overlap = null;
        Collider[] remainingParts = Structure != null ? GetStructureParts() : null;
        if (remainingParts != null && remainingParts.Length == 0)
        {
            DestroyPiece();
            return;
        }
        Collider[] attackParts = remainingParts;
        Dictionary<Collider, Vector3> actualOverlaps = null;
        Vector3 overlapCenter = position;
        int boxCount = collisionCenters == null ? 1 : collisionCenters.Length;
        for (int box = 0; box < boxCount; box++)
        {
            GetCollisionBox(box, null, position, rotation, out Vector3 center, out Vector3 extents,
                out Quaternion boxRotation);
            int overlapCount = QueryOverlaps(center, extents, boxRotation, ref overlapBuffer);
            for (int index = 0; index < overlapCount; index++)
            {
                Collider candidate = overlapBuffer[index];
                if (ownedParts.Contains(candidate)) continue;
                FallingScrap scrap = candidate.GetComponentInParent<FallingScrap>();
                if (scrap == this)
                    continue;
                if (scrap != null && scrap.IsCollisionProxy(candidate))
                    continue;
                PlayerStats player = candidate.GetComponentInParent<PlayerStats>();
                if (candidate.isTrigger && player == null && scrap == null)
                    continue;
                Vector3 candidateCenter = center;
                if (remainingParts != null)
                {
                    if (actualOverlaps == null) actualOverlaps = FindPartOverlaps(attackParts);
                    if (!actualOverlaps.TryGetValue(candidate, out candidateCenter))
                        continue;
                }
                if (overlap == null || player != null)
                {
                    overlap = candidate;
                    overlapCenter = candidateCenter;
                }
                if (player != null)
                    break;
            }
            if (overlap != null && overlap.GetComponentInParent<PlayerStats>() != null)
                break;
        }

        if (overlap != null)
        {
            IDamageable physical = overlap.GetComponentInParent<ScrapPhysicsFragment>();
            if (physical == null) physical = overlap.GetComponentInParent<FlamingBarrel>();
            if (physical != null)
            {
                if (size == ScrapSize.Small)
                {
                    DestroyPiece();
                    return;
                }
                Vector3 point = overlap.ClosestPoint(overlapCenter);
                physical.TakeDamage(1, null);
                BreakOff(null, point);
                if (!impacted) transform.position = position + Vector3.down * (fallSpeed * Time.fixedDeltaTime);
                return;
            }
            FallingScrap scrap = overlap.GetComponentInParent<FallingScrap>();
            if (scrap != null)
            {
                if (ResolveScrapImpact(scrap, overlap, overlap.ClosestPoint(overlapCenter)))
                    transform.position = position + Vector3.down * (fallSpeed * Time.fixedDeltaTime);
                return;
            }
            Vector3 closest = overlap.ClosestPoint(overlapCenter);
            Vector3 normal = (overlapCenter - closest).normalized;
            Impact(overlap, closest, normal.sqrMagnitude > 0f ? normal : Vector3.up, position);
            return;
        }

        float distance = fallSpeed * Time.fixedDeltaTime;
        RaycastHit nearest = default;
        bool foundHit = false;
        Dictionary<Collider, RaycastHit> actualHits = null;
        for (int box = 0; box < boxCount; box++)
        {
            GetCollisionBox(box, null, position, rotation, out Vector3 center, out Vector3 extents,
                out Quaternion boxRotation);
            int hitCount = QueryCasts(center, extents, boxRotation, distance, ref castBuffer);
            for (int index = 0; index < hitCount; index++)
            {
                RaycastHit hit = castBuffer[index];
                if (ownedParts.Contains(hit.collider)) continue;
                FallingScrap scrap = hit.collider.GetComponentInParent<FallingScrap>();
                if (scrap == this)
                    continue;
                if (scrap != null && scrap.IsCollisionProxy(hit.collider))
                    continue;
                if (hit.collider.isTrigger && scrap == null &&
                    hit.collider.GetComponentInParent<PlayerStats>() == null)
                    continue;
                RaycastHit actualHit = hit;
                if (remainingParts != null)
                {
                    if (actualHits == null) actualHits = FindPartHits(attackParts, distance);
                    if (!actualHits.TryGetValue(hit.collider, out actualHit))
                        continue;
                }
                if (!foundHit || actualHit.distance < nearest.distance)
                {
                    nearest = actualHit;
                    foundHit = true;
                }
            }
        }

        if (foundHit)
        {
            IDamageable physical = nearest.collider.GetComponentInParent<ScrapPhysicsFragment>();
            if (physical == null) physical = nearest.collider.GetComponentInParent<FlamingBarrel>();
            if (physical != null)
            {
                if (size == ScrapSize.Small)
                {
                    DestroyPiece();
                    return;
                }
                physical.TakeDamage(1, null);
                BreakOff(null, nearest.point);
                if (!impacted) transform.position = position + Vector3.down * nearest.distance;
                return;
            }
            FallingScrap scrap = nearest.collider.GetComponentInParent<FallingScrap>();
            if (scrap != null)
            {
                if (ResolveScrapImpact(scrap, nearest.collider, nearest.point))
                    transform.position = position + Vector3.down * nearest.distance;
                return;
            }
            Impact(nearest.collider, nearest.point, nearest.normal, position + Vector3.down * nearest.distance);
            return;
        }

        transform.position = position + Vector3.down * distance;
    }

    private void GetCollisionBox(int index, Collider[] parts, Vector3 position, Quaternion rotation,
        out Vector3 center, out Vector3 extents, out Quaternion boxRotation)
    {
        if (parts != null)
        {
            Collider part = parts[index];
            Bounds local = LocalBounds(part);
            center = part.transform.TransformPoint(local.center);
            extents = Vector3.Scale(local.size, part.transform.lossyScale) * 0.5f;
            boxRotation = part.transform.rotation;
            return;
        }
        center = position + rotation * (collisionCenters == null ? Vector3.zero : collisionCenters[index]);
        extents = collisionCenters == null ? halfExtents : collisionHalfExtents;
        // Include raised caps, including those on concave cell boundaries and thin walls.
        extents += Vector3.one * collisionPadding;
        boxRotation = rotation;
    }

    private Dictionary<Collider, Vector3> FindPartOverlaps(Collider[] parts)
    {
        Dictionary<Collider, Vector3> overlaps = preciseOverlaps;
        overlaps.Clear();
        foreach (Collider part in parts)
        {
            if (!part.enabled)
                continue;
            Bounds local = LocalBounds(part);
            Vector3 center = part.transform.TransformPoint(local.center);
            Vector3 extents = Vector3.Scale(local.size, part.transform.lossyScale) * 0.5f;
            int count = QueryOverlaps(center, extents, part.transform.rotation, ref partOverlapBuffer);
            for (int index = 0; index < count; index++)
            {
                Collider candidate = partOverlapBuffer[index];
                if (ownedParts.Contains(candidate)) continue;
                FallingScrap scrap = candidate.GetComponentInParent<FallingScrap>();
                if (scrap == this || (scrap != null && scrap.IsCollisionProxy(candidate)))
                    continue;
                if (part is MeshCollider && !Physics.ComputePenetration(part, part.transform.position,
                    part.transform.rotation, candidate, candidate.transform.position, candidate.transform.rotation,
                    out _, out _)) continue;
                if (!overlaps.ContainsKey(candidate))
                    overlaps.Add(candidate, center);
            }
        }
        return overlaps;
    }

    private Dictionary<Collider, RaycastHit> FindPartHits(Collider[] parts, float distance)
    {
        Dictionary<Collider, RaycastHit> nearest = preciseHits;
        nearest.Clear();
        foreach (Collider part in parts)
        {
            if (!part.enabled)
                continue;
            Bounds local = LocalBounds(part);
            Vector3 center = part.transform.TransformPoint(local.center);
            Vector3 extents = Vector3.Scale(local.size, part.transform.lossyScale) * 0.5f;
            int count = QueryCasts(center, extents, part.transform.rotation, distance, ref partCastBuffer);
            for (int index = 0; index < count; index++)
            {
                RaycastHit hit = partCastBuffer[index];
                if (ownedParts.Contains(hit.collider)) continue;
                FallingScrap scrap = hit.collider.GetComponentInParent<FallingScrap>();
                if (scrap == this || (scrap != null && scrap.IsCollisionProxy(hit.collider)))
                    continue;
                if (!nearest.TryGetValue(hit.collider, out RaycastHit previous) || hit.distance < previous.distance)
                    nearest[hit.collider] = hit;
            }
        }
        return nearest;
    }

    private bool ResolveScrapImpact(FallingScrap other, Collider hitCollider, Vector3 point)
    {
        if (size == ScrapSize.Small)
        {
            DestroyPiece();
            return false;
        }
        if (other.size == ScrapSize.Small)
        {
            other.DestroyPiece();
            return !impacted;
        }
        if (Time.fixedTime < nextScrapImpactAt || Time.fixedTime < other.nextScrapImpactAt)
            return !impacted;
        nextScrapImpactAt = other.nextScrapImpactAt = Time.fixedTime + 0.06f;
        other.BreakOff(hitCollider, point);
        BreakOff(null, point);
        return !impacted;
    }

    private void BreakOff(Collider hitCollider, Vector3 point)
    {
        Transform parts = Structure;
        if (parts == null && IsHeavy && GetComponent<Renderer>() != null)
        {
            SplitSolidScrap();
            parts = Structure;
            hitCollider = null;
        }

        if (parts == null)
        {
            FadeWholePiece();
            return;
        }

        if (hitCollider == null || !hitCollider.transform.IsChildOf(parts) || !hitCollider.enabled)
        {
            float nearest = float.PositiveInfinity;
            hitCollider = null;
            foreach (Collider part in parts.GetComponentsInChildren<Collider>())
            {
                if (!part.enabled) continue;
                float distance = (part.ClosestPoint(point) - point).sqrMagnitude;
                if (distance >= nearest) continue;
                nearest = distance;
                hitCollider = part;
            }
        }
        if (hitCollider == null)
        {
            DestroyPiece();
            return;
        }
        if (IsAssembly)
        {
            partDamage.TryGetValue(hitCollider, out int hits);
            if (hits == 0)
            {
                partDamage[hitCollider] = 1;
                BurnPart(hitCollider, point, (point - hitCollider.bounds.center).normalized);
                GetComponent<ScrapRenderBatch>()?.Rebuild();
                return;
            }
            partDamage.Remove(hitCollider);
        }
        Collider[] formerStructure = GetComponentsInChildren<Collider>();
        DetachPart(hitCollider, point, formerStructure);
        if (IsAssembly)
        {
            Collider[] modules = GetStructureParts();
            List<int>[] connections = GetModuleConnections(modules, out _);
            var disconnected = new bool[modules.Length];
            RetainConnectedCore(connections, disconnected);
            for (int i = 0; i < modules.Length; i++)
                if (disconnected[i]) DetachPart(modules[i], point, formerStructure);
        }
        if (parts.GetComponentsInChildren<Collider>().Length == 0)
            DestroyPiece();
        else
            GetComponent<ScrapRenderBatch>()?.Rebuild();
    }

    private void DetachPart(Collider hitCollider, Vector3 point, Collider[] formerStructure)
    {
        partDamage.Remove(hitCollider);
        GameObject broken = hitCollider.gameObject;
        hitCollider.enabled = false;
        broken.transform.SetParent(null, true);
        Renderer renderer = broken.GetComponent<Renderer>();
        if (renderer != null) renderer.enabled = true;
        partCacheDirty = true;
        Vector3 dimensions = broken.transform.lossyScale;
        if (Mathf.Max(dimensions.x, dimensions.y, dimensions.z) <= 14f &&
            Random.value < physicsFragmentChance)
            broken.AddComponent<ScrapPhysicsFragment>().Initialize(fallSpeed, point, formerStructure);
        else
            broken.AddComponent<ScrapBreakaway>().Begin(fallSpeed);
    }

    private void SplitSolidScrap()
    {
        Renderer source = GetComponent<Renderer>();
        GameObject root = new GameObject("Scrap structure");
        root.transform.SetParent(transform, false);
        structure = root.transform;
        partCacheDirty = true;
        int axis = halfExtents.x >= halfExtents.y && halfExtents.x >= halfExtents.z ? 0 :
            halfExtents.y >= halfExtents.z ? 1 : 2;
        for (int i = 0; i < 4; i++)
        {
            GameObject part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.name = "Scrap section";
            part.transform.SetParent(structure, false);
            Vector3 position = Vector3.zero;
            position[axis] = -0.5f + (i + 0.5f) * 0.25f;
            Vector3 partScale = Vector3.one;
            partScale[axis] = 0.25f;
            part.transform.localPosition = position;
            part.transform.localScale = partScale;
            part.GetComponent<Renderer>().sharedMaterial = source.sharedMaterial;
            ScrapMetalMesh.Apply(part.transform);
            Collider partCollider = part.GetComponent<Collider>();
            partCollider.isTrigger = !impacted;
        }
        source.enabled = false;
        foreach (Collider collider in GetComponents<Collider>())
            collider.enabled = false;
        Physics.SyncTransforms();
    }

    private void FadeWholePiece()
    {
        impacted = true;
        embedding = false;
        foreach (Collider pieceCollider in GetComponentsInChildren<Collider>())
            pieceCollider.enabled = false;
        FallingScrapEffects.StopTrail(trail);
        trail = null;
        transform.SetParent(null, true);
        enabled = false;
        gameObject.AddComponent<ScrapBreakaway>().Begin(fallSpeed);
    }

    private void DestroyPiece()
    {
        impacted = true;
        penetrating = false;
        foreach (Collider pieceCollider in GetComponentsInChildren<Collider>())
            pieceCollider.enabled = false;
        FallingScrapEffects.StopTrail(trail);
        trail = null;
        Destroy(gameObject);
    }

    private void Impact(Collider other, Vector3 position, Vector3 normal, Vector3 impactCenter)
    {
        impacted = true;
        TerrainCollider ground = other as TerrainCollider;
        if (IsHeavy && ground != null && normal.y > 0.4f)
        {
            Terrain terrain = ground.GetComponent<Terrain>();
            if (terrain != null)
            {
                impactTerrain = terrain;
                terrainImpactPoint = position;
                terrainImpactNormal = normal;
                transform.position = impactCenter;
                float extent = VerticalExtent(transform.rotation);
                float surface = ScrapImpactTerrain.SurfaceHeight(impactCenter, terrain);
                // Center the crater under the wreck rather than under its first contacting corner.
                if (ScrapImpactTerrain.FindTerrain(impactCenter) != null)
                    terrainImpactPoint = new Vector3(impactCenter.x, surface, impactCenter.z);
                float targetY = IsAssembly
                    ? terrainImpactPoint.y + extent - Mathf.Max(CraterDepth, extent * 0.4f)
                    : Mathf.Min(impactCenter.y - Mathf.Max(0.75f, extent * 0.5f), surface + extent * 0.15f);
                penetrationEnd = new Vector3(impactCenter.x, targetY, impactCenter.z);
                penetrating = true;
                return;
            }
        }
        PlayerStats player = other.GetComponentInParent<PlayerStats>();
        if (player != null && size != ScrapSize.Small)
            player.TakeDamage(IsHeavy ? Mathf.Max(1, player.CurrentHealth) : damage);

        EmitImpact(position, normal, impactCenter);
        Destroy(gameObject);
    }

    private void EmitImpact(Vector3 position, Vector3 normal, Vector3 impactCenter)
    {
        FallingScrapEffects.StopTrail(trail);
        trail = null;
        if (effectsMaterial != null)
        {
            if (IsAssembly && collisionCenters != null && collisionCenters.Length > 0)
                FallingScrapEffects.CreateAssemblyImpact(position, normal, impactCenter, transform.rotation,
                    collisionCenters, collisionHalfExtents, effectsMaterial, effectsIntensity);
            else
                FallingScrapEffects.CreateImpact(position, normal, effectsMaterial,
                    IsHeavy ? effectsScale * 2f : effectsScale, effectsIntensity);
        }

    }

    private void AdvancePenetration(float deltaTime)
    {
        if (impactTerrain == null)
        {
            Debug.LogWarning("Cannot finish scrap impact because its ground terrain was removed.", this);
            DestroyPiece();
            return;
        }
        transform.position = Vector3.MoveTowards(transform.position, penetrationEnd, fallSpeed * deltaTime);
        if (transform.position != penetrationEnd) return;
        penetrating = false;
        float extent = VerticalExtent(transform.rotation);
        float depth = IsAssembly ? Mathf.Max(CraterDepth, terrainImpactPoint.y - transform.position.y + extent) : CraterDepth;
        if (!ScrapImpactTerrain.CreateCraterAcrossTerrains(terrainImpactPoint, CraterRadius, depth))
        {
            DestroyPiece();
            return;
        }
        Vector3 center = transform.position;
        float surface = ScrapImpactTerrain.SurfaceHeight(center, impactTerrain);
        embedStart = center;
        embedEnd = new Vector3(center.x, Mathf.Min(center.y, surface + extent * (IsAssembly ? 1f : 0.15f)), center.z);
        embedElapsed = 0f;
        embedding = true;
        EmitImpact(terrainImpactPoint, terrainImpactNormal, center);
        transform.SetParent(null, true);
        MakeEmbeddedSolid();
    }

    private void OnDestroy()
    {
        ClearCollisionReferences();
        FallingScrapEffects.StopTrail(trail);
        trail = null;
    }

    private void ClearCollisionReferences()
    {
        preciseOverlaps.Clear();
        preciseHits.Clear();
        System.Array.Clear(overlapBuffer, 0, overlapBuffer.Length);
        System.Array.Clear(partOverlapBuffer, 0, partOverlapBuffer.Length);
        System.Array.Clear(castBuffer, 0, castBuffer.Length);
        System.Array.Clear(partCastBuffer, 0, partCastBuffer.Length);
    }
}

internal sealed class ScrapBreakaway : MonoBehaviour
{
    private const float FadeDuration = 2f;
    private Material fadeMaterial;
    private Color color;
    private float elapsed;
    private float fallSpeed;

    public void Begin(float speed)
    {
        fallSpeed = Mathf.Min(speed * 0.25f, 12f);
        Renderer partRenderer = GetComponent<Renderer>();
        if (partRenderer == null)
            return;

        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null)
        {
            Debug.LogError("Breaking scrap requires the URP Lit shader for fading.", this);
            return;
        }

        Material source = partRenderer.sharedMaterial;
        color = source != null && source.HasProperty("_BaseColor") ? source.GetColor("_BaseColor") :
            source != null && source.HasProperty("_Color") ? source.GetColor("_Color") :
            new Color(0.28f, 0.32f, 0.34f);
        fadeMaterial = source != null && source.shader == shader ? new Material(source) : new Material(shader);
        if (source != null && source.HasProperty("_BaseMap"))
            fadeMaterial.SetTexture("_BaseMap", source.GetTexture("_BaseMap"));
        else if (source != null && source.HasProperty("_MainTex"))
            fadeMaterial.SetTexture("_BaseMap", source.GetTexture("_MainTex"));
        if (source != null)
        {
            string textureProperty = source.HasProperty("_BaseMap") ? "_BaseMap" :
                source.HasProperty("_MainTex") ? "_MainTex" : null;
            if (textureProperty != null)
            {
                fadeMaterial.SetTextureScale("_BaseMap", source.GetTextureScale(textureProperty));
                fadeMaterial.SetTextureOffset("_BaseMap", source.GetTextureOffset(textureProperty));
            }
        }
        fadeMaterial.SetColor("_BaseColor", color);
        fadeMaterial.SetFloat("_Surface", 1f);
        fadeMaterial.SetFloat("_Blend", 0f);
        fadeMaterial.SetFloat("_ZWrite", 0f);
        fadeMaterial.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        fadeMaterial.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        fadeMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        fadeMaterial.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        partRenderer.sharedMaterial = fadeMaterial;
        partRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    private void Update()
    {
        elapsed += Time.deltaTime;
        transform.position += Vector3.down * (fallSpeed * Time.deltaTime);
        if (fadeMaterial != null)
        {
            Color faded = color;
            faded.a *= 1f - Mathf.Clamp01(elapsed / FadeDuration);
            fadeMaterial.SetColor("_BaseColor", faded);
        }
        if (elapsed >= FadeDuration)
            Destroy(gameObject);
    }

    private void OnDestroy()
    {
        if (fadeMaterial != null)
            Destroy(fadeMaterial);
    }
}