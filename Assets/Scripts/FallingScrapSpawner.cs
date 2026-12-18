using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class FallingScrapSpawner : MonoBehaviour
{
    private const float BeamRatio = 0.09f;
    private const float PanelThicknessRatio = 0.35f;
    private const float ModuleSize = 6f;
    private const float ModuleBeamWidth = 12f * BeamRatio;
    private const float InitialDebrisReferenceArea = 160000f;
    private enum HeavyFragmentShape
    {
        Corridor,
        DamagedCorridor,
        Wall,
        Pillar
    }

    private enum ShipAssemblyShape
    {
        Block,
        LShape,
        Cross,
        Rectangular
    }

    private struct AssemblyBevel
    {
        public Vector3 Corner;
        public int AxisA, AxisB, Along;
        public int DirectionA, DirectionB;
        public bool Concave;
    }

    [Header("Spawning")] [SerializeField] private PlayerStats player;
    [SerializeField, Min(0.1f)] private float spawnInterval = 0.12f;
    [SerializeField, Min(0f)] private float spawnRadius = 120f;
    [SerializeField, Min(1f)] private float spawnHeight = 150f;
    [SerializeField, Min(1)] private int maxActivePieces = 80;

    [Header("Scrap Types")] [SerializeField, Range(0f, 1f)]
    private float wreckChance = 0.002f;

    [SerializeField, Range(0f, 1f)]
    private float assemblyChance = 0.005f;

    [SerializeField, Range(0f, 1f)]
    private float giantChance = 0.025f;

    [SerializeField, Range(0f, 1f)] private float largeChance = 0.09375f;
    [SerializeField, Range(0f, 1f)] private float mediumChance = 0.21875f;
    [SerializeField, Min(1)] private int mediumDamage = 1;

    [Header("Flaming Barrels")]
    [SerializeField, Range(0f, 1f)] private float barrelChance = 0.025f;
    [SerializeField, Range(0f, 1f)] private float barrelImpactExplosionChance = 0.5f;
    [SerializeField, Min(0.1f)] private float barrelFuse = 3f;

    [Header("Fall Speeds")]
    [Tooltip("Fall speed in units per second for small and medium scrap.")]
    [SerializeField, Min(0.1f)] private float normalFallSpeed = 24f;
    [Tooltip("Fall speed in units per second for large scrap, capped by the normal fall speed.")]
    [SerializeField, Min(0.1f)] private float largeFallSpeed = 19f;
    [Tooltip("Fall speed in units per second for giant scrap, capped by the large and normal fall speeds.")]
    [SerializeField, Min(0.1f)] private float giantFallSpeed = 16f;
    [Tooltip("Fall speed in units per second for ship assemblies, capped by the other fall speeds.")]
    [SerializeField, Min(0.1f)] private float assemblyFallSpeed = 12f;

    [Tooltip("Fall speed for the largest ship wrecks, capped by the assembly fall speed.")]
    [SerializeField, Min(0.1f)] private float wreckFallSpeed = 8f;

    [Header("Initial Buried Debris")]
    [Tooltip("Pieces per 160,000 square units of active terrain. Edges have denser, larger wreckage than centers.")]
    [SerializeField, Min(0)] private int initialEmbeddedPieces = 14;
    [Tooltip("Safety limit for terrain-wide pre-generated wreckage.")]
    [SerializeField, Min(1)] private int maxInitialEmbeddedPieces = 180;
    [Tooltip("Fraction of each fragment's height left above the surface.")]
    [SerializeField, Range(0.1f, 0.8f)] private float exposedRatio = 0.35f;

    [Header("Appearance")]
    [SerializeField] private Material scrapMaterial;

    [Tooltip("Chance for a ship assembly to contain a framed ramp tile and a flat landing.")]
    [SerializeField, Range(0f, 1f)] private float rampTileChance = 0.5f;

    [Tooltip("Base fraction of modules ripped out across several sides. Assemblies increase this by 35%, wrecks by 70%; disconnected remnants are removed too.")]
    [SerializeField, Range(0f, 0.75f)] private float initialAssemblyDamage = 0.3f;
    [Tooltip("Chance for an assembly to start within 12 degrees of upright and retain a walkable tilt while falling.")]
    [SerializeField, Range(0f, 1f)] private float uprightAssemblyChance = 0.8f;
    [Header("Fire and Explosions")] [SerializeField]
    private bool enableEffects = true;

    [SerializeField, Range(0.1f, 3f)] private float effectsIntensity = 1f;

    [Tooltip("Optional particle material. Leave empty to use the included soft particle shader.")] [SerializeField]
    private Material effectsMaterial;

    private Material generatedMaterial;
    private Material generatedEffectsMaterial;
    private float nextSpawnTime;
    private PlayerWakeUp wakeUp;

    private void Start()
    {
        if (player == null)
            player = FindAnyObjectByType<PlayerStats>();
        if (player == null)
        {
            Debug.LogError("Falling scrap requires a player with PlayerStats.", this);
            enabled = false;
            return;
        }

        if (scrapMaterial == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
            {
                Debug.LogError("Falling scrap requires a material or the URP Lit shader.", this);
                enabled = false;
                return;
            }

            generatedMaterial = new Material(shader);
            generatedMaterial.enableInstancing = true;
            generatedMaterial.SetColor("_BaseColor", new Color(0.28f, 0.32f, 0.34f));
            generatedMaterial.SetFloat("_Metallic", 0.8f);
            generatedMaterial.SetFloat("_Smoothness", 0.45f);
        }

        if (enableEffects && effectsMaterial == null)
        {
            Shader shader = Resources.Load<Shader>("ScrapParticles");
            if (shader == null || !shader.isSupported)
            {
                Debug.LogError("The falling scrap particle shader is missing or unsupported.", this);
                enabled = false;
                return;
            }

            generatedEffectsMaterial = new Material(shader);
        }

        wakeUp = player.GetComponentInChildren<PlayerWakeUp>();
        nextSpawnTime = Time.time + Mathf.Max(0.1f, spawnInterval);
        StartCoroutine(SpawnInitialDebris());
    }

    private void Update()
    {
        if (player == null || player.dead || (wakeUp != null && wakeUp.IsWakingUp) || Time.time < nextSpawnTime)
            return;

        nextSpawnTime = Time.time + Mathf.Max(0.1f, spawnInterval);
        int activePieces = 0;
        foreach (Transform child in transform)
            if (child.GetComponent<FallingScrap>() != null || child.GetComponent<FlamingBarrel>() != null) activePieces++;
        if (activePieces >= Mathf.Max(1, maxActivePieces))
            return;

        float roll = Random.value;
        float wreckThreshold = Mathf.Clamp01(wreckChance);
        float assemblyThreshold = wreckThreshold + Mathf.Clamp01(assemblyChance);
        float giantThreshold = assemblyThreshold + Mathf.Clamp01(giantChance);
        float largeThreshold = giantThreshold + Mathf.Clamp01(largeChance);
        FallingScrap.ScrapSize size = roll < wreckThreshold
            ? FallingScrap.ScrapSize.ShipWreck
            : roll < assemblyThreshold ? FallingScrap.ScrapSize.ShipAssembly
            : roll < giantThreshold
                ? FallingScrap.ScrapSize.Giant
                : roll < largeThreshold
                    ? FallingScrap.ScrapSize.Large
                    : roll < largeThreshold + Mathf.Clamp01(mediumChance)
                        ? FallingScrap.ScrapSize.Medium
                        : FallingScrap.ScrapSize.Small;

        Vector2 offset = Random.insideUnitCircle * Mathf.Max(0f, spawnRadius);
        Vector3 position = player.transform.position + new Vector3(offset.x, Mathf.Max(1f, spawnHeight), offset.y);
        float mediumThreshold = largeThreshold + Mathf.Clamp01(mediumChance);
        if (roll >= mediumThreshold && roll < mediumThreshold + Mathf.Clamp01(barrelChance))
        {
            CreateBarrel(position);
            return;
        }
        CreatePiece(size, position, true);
    }

    private FlamingBarrel CreateBarrel(Vector3 position)
    {
        GameObject barrel = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        barrel.name = "Falling flaming barrel";
        barrel.transform.SetParent(transform, true);
        barrel.transform.SetPositionAndRotation(position, Random.rotation);
        barrel.transform.localScale = new Vector3(0.9f, 0.7f, 0.9f);
        barrel.GetComponent<Renderer>().sharedMaterial = scrapMaterial != null ? scrapMaterial : generatedMaterial;
        for (int side = -1; side <= 1; side += 2)
        {
            GameObject band = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            band.name = "Barrel band";
            band.transform.SetParent(barrel.transform, false);
            band.transform.localPosition = Vector3.up * (side * 0.65f);
            band.transform.localScale = new Vector3(1.04f, 0.06f, 1.04f);
            band.GetComponent<Collider>().enabled = false;
            band.GetComponent<Renderer>().sharedMaterial = barrel.GetComponent<Renderer>().sharedMaterial;
        }
        FlamingBarrel hazard = barrel.AddComponent<FlamingBarrel>();
        hazard.Initialize(Random.value < barrelImpactExplosionChance, barrelFuse, normalFallSpeed,
            enableEffects ? (effectsMaterial != null ? effectsMaterial : generatedEffectsMaterial) : null,
            effectsIntensity, player.transform.position.y - Mathf.Max(100f, spawnHeight), Random.value >= 0.1f);
        return hazard;
    }

    public FallingScrap CreateDisplayPiece(FallingScrap.ScrapSize size, Vector3 position, Material material)
    {
        return CreatePieceCore(size, position, false, material, true);
    }

    private FallingScrap CreatePiece(FallingScrap.ScrapSize size, Vector3 position, bool falling)
    {
        return CreatePieceCore(size, position, falling, scrapMaterial != null ? scrapMaterial : generatedMaterial, false);
    }

    private FallingScrap CreatePieceCore(FallingScrap.ScrapSize size, Vector3 position, bool falling,
        Material material, bool display)
    {
        bool wreck = size == FallingScrap.ScrapSize.ShipWreck;
        bool assembly = wreck || size == FallingScrap.ScrapSize.ShipAssembly;
        float cellSize = wreck ? 24f : 12f;
        ShipAssemblyShape assemblyShape = assembly
            ? (ShipAssemblyShape)Random.Range(0, 4) : ShipAssemblyShape.Block;
        bool heavy = size == FallingScrap.ScrapSize.Large || size == FallingScrap.ScrapSize.Giant;
        HeavyFragmentShape shape = heavy ? (HeavyFragmentShape)Random.Range(0, 4) : HeavyFragmentShape.Corridor;
        Vector3 dimensions = assembly ? (Vector3)AssemblyGridSize(assemblyShape) * cellSize :
            size == FallingScrap.ScrapSize.Giant ? Vector3.one * 12f :
            size == FallingScrap.ScrapSize.Large ? Vector3.one * 7f :
            size == FallingScrap.ScrapSize.Medium ? new Vector3(1.4f, 0.6f, 1.2f) :
            new Vector3(0.4f, 0.15f, 0.35f);
        if (heavy)
            dimensions = HeavyFragmentDimensions(dimensions.x, shape);
        float speed = assembly ? Mathf.Min(assemblyFallSpeed, giantFallSpeed, largeFallSpeed, normalFallSpeed) :
            size == FallingScrap.ScrapSize.Giant ? Mathf.Min(giantFallSpeed, largeFallSpeed, normalFallSpeed) :
            size == FallingScrap.ScrapSize.Large ? Mathf.Min(largeFallSpeed, normalFallSpeed) : normalFallSpeed;
        if (wreck) speed = Mathf.Min(wreckFallSpeed, speed);

        GameObject piece = GameObject.CreatePrimitive(PrimitiveType.Cube);
        piece.name = size + " Falling Scrap";
        piece.transform.SetParent(transform, true);
        Quaternion rotation = assembly ? AssemblySpawnRotation(uprightAssemblyChance) :
            heavy && shape == HeavyFragmentShape.Pillar
            ? Quaternion.Euler(0f, Random.Range(0f, 360f), 0f)
            : Random.rotation;
        if (display) rotation = Quaternion.identity;
        piece.transform.SetPositionAndRotation(position, rotation);
        piece.transform.localScale = dimensions;
        piece.GetComponent<Collider>().isTrigger = true;
        piece.GetComponent<Renderer>().sharedMaterial = material;
        if (assembly)
        {
            piece.GetComponent<Renderer>().enabled = false;
            CreateShipAssembly(piece.transform, material, assemblyShape);
            CreateAssemblyBevels(piece.transform, material, assemblyShape);
            if (Random.value < rampTileChance)
                CreateAssemblyRamp(piece.transform, material, assemblyShape);
            if (Random.value < 0.5f)
                CreateInteriorSlopedRoof(piece.transform, material, assemblyShape);
        }
        else if (heavy && (shape == HeavyFragmentShape.Corridor || shape == HeavyFragmentShape.DamagedCorridor))
        {
            piece.GetComponent<Renderer>().enabled = false;
            CreateHallway(piece.transform, Random.value < 0.5f, material, shape == HeavyFragmentShape.DamagedCorridor);
        }
        else if (heavy && shape == HeavyFragmentShape.Wall)
        {
            piece.GetComponent<Renderer>().enabled = false;
            CreateFramedTile(piece.transform, "Scrap structure", Vector3.zero, Quaternion.Euler(90f, 0f, 0f),
                Vector3.one, 0.09f, material);
        }
        else if (heavy && shape == HeavyFragmentShape.Pillar)
        {
            piece.GetComponent<Renderer>().enabled = false;
            GameObject structure = new GameObject("Scrap structure");
            structure.transform.SetParent(piece.transform, false);
            CreateHallwayPart(structure.transform, "Frame", Vector3.zero, Vector3.one, material);
            CreateFrameJunctions(structure.transform, material, true);
        }
        else
            ScrapMetalMesh.Apply(piece.transform);
        FallingScrap fragment = piece.AddComponent<FallingScrap>();
        bool walkableAssembly = assembly && Vector3.Angle(rotation * Vector3.up, Vector3.up) <= 12.01f;
        fragment.Initialize(size, dimensions, speed, mediumDamage,
            walkableAssembly ? Vector3.up * Random.Range(-2f, 2f) :
                Random.onUnitSphere * (assembly ? Random.Range(4f, 10f) : Random.Range(10f, 25f)));
        if (assembly)
        {
            ConfigureAssemblyCollision(fragment, assemblyShape);
            if (!display)
                fragment.ApplyInitialDamage(Mathf.Min(0.75f, initialAssemblyDamage * (wreck ? 1.7f : 1.35f)));
        }
        if (display)
        {
            fragment.PlaceEmbedded(position, 1f);
            fragment.name = size + " Display Scrap";
        }
        else
            fragment.SetDespawnHeight(player.transform.position.y - Mathf.Max(100f, spawnHeight));
        if (falling && enableEffects)
            fragment.InitializeEffects(effectsMaterial != null ? effectsMaterial : generatedEffectsMaterial,
                effectsIntensity);
        return fragment;
    }

    private IEnumerator SpawnInitialDebris()
    {
        yield return null;
        if (initialEmbeddedPieces <= 0) yield break;
        var terrains = new List<Terrain>();
        float totalArea = 0f;
        foreach (Terrain terrain in Terrain.activeTerrains)
        {
            TerrainData data = terrain.terrainData;
            TerrainCollider collider = terrain.GetComponent<TerrainCollider>();
            if (data == null || collider == null || collider.terrainData != data)
            {
                Debug.LogError("Initial scrap requires terrains with matching visual and collider data.", terrain);
                continue;
            }
            terrains.Add(terrain);
            totalArea += data.size.x * data.size.z;
        }
        if (terrains.Count == 0 || totalArea <= 0f)
        {
            Debug.LogWarning("Initial scrap requires active terrain surfaces.", this);
            yield break;
        }
        int budget = Mathf.Max(1, maxInitialEmbeddedPieces);
        float estimate = initialEmbeddedPieces * totalArea / InitialDebrisReferenceArea;
        int remaining = Mathf.Min(budget, Mathf.Max(terrains.Count,
            estimate >= budget ? budget : Mathf.CeilToInt(estimate)));
        if (budget < terrains.Count)
            Debug.LogWarning("The initial scrap budget is too small to populate every terrain.", this);
        float remainingArea = totalArea;
        GameObject debrisRoot = null;
        var footprints = new List<(Vector3 center, float radius)>();
        for (int terrainIndex = 0; terrainIndex < terrains.Count && remaining > 0; terrainIndex++)
        {
            Terrain terrain = terrains[terrainIndex];
            Vector3 dimensions = terrain.terrainData.size;
            float area = dimensions.x * dimensions.z;
            int reserved = Mathf.Min(terrains.Count - terrainIndex - 1, remaining - 1);
            int target = Mathf.Clamp(Mathf.RoundToInt(remaining * area / remainingArea), 1, remaining - reserved);
            remaining -= target;
            remainingArea -= area;
            int placed = 0;
            for (int attempt = 0; attempt < target * 30 && placed < target; attempt++)
            {
                if (player == null || terrain == null) yield break;
                if (attempt % 8 == 7)
                {
                    yield return null;
                    if (player == null || terrain == null) yield break;
                }
                Vector2 unitPoint = new Vector2(Random.value, Random.value);
                float edge = InitialEdgeStrength(unitPoint);
                if (Random.value > InitialDensityWeight(edge)) continue;
                TerrainData data = terrain.terrainData;
                int holeX = Mathf.Min((int)(unitPoint.x * data.holesResolution), data.holesResolution - 1);
                int holeZ = Mathf.Min((int)(unitPoint.y * data.holesResolution), data.holesResolution - 1);
                if (data.IsHole(holeX, holeZ)) continue;
                if (data.GetInterpolatedNormal(unitPoint.x, unitPoint.y).y < 0.5f) continue;
                FallingScrap.ScrapSize size = InitialScrapSize(edge, Random.value);
                float radius = size == FallingScrap.ScrapSize.ShipWreck ? 64f :
                    size == FallingScrap.ScrapSize.ShipAssembly ? 32f : size == FallingScrap.ScrapSize.Giant ? 11f :
                    size == FallingScrap.ScrapSize.Large ? 7f : 1.5f;
                Vector3 point = terrain.transform.position +
                    new Vector3(unitPoint.x * dimensions.x, data.GetInterpolatedHeight(unitPoint.x, unitPoint.y),
                        unitPoint.y * dimensions.z);
                Vector3 flatPoint = new Vector3(point.x, 0f, point.z);
                Vector3 flatPlayer = new Vector3(player.transform.position.x, 0f, player.transform.position.z);
                float grid = 1.1f * Mathf.Max(dimensions.x, dimensions.z) / (data.heightmapResolution - 1);
                if (Vector3.Distance(flatPoint, flatPlayer) < Mathf.Max(radius, grid) + 8f) continue;
                bool crowded = false;
                foreach (var footprint in footprints)
                    if (Vector3.Distance(flatPoint, footprint.center) < radius + footprint.radius)
                    {
                        crowded = true;
                        break;
                    }
                if (crowded) continue;
                FallingScrap fragment = CreatePiece(size, point, false);
                if (!fragment.PlaceEmbedded(point, exposedRatio, terrain))
                {
                    Destroy(fragment.gameObject);
                    continue;
                }
                if (debrisRoot == null)
                {
                    debrisRoot = new GameObject("Initial crash debris");
                    debrisRoot.transform.SetParent(transform, false);
                }
                fragment.transform.SetParent(debrisRoot.transform, true);
                footprints.Add((flatPoint, radius));
                placed++;
                if (placed % 2 == 0) yield return null;
            }
            if (placed < target)
                Debug.LogWarning($"Placed {placed} of {target} initial scrap pieces on {terrain.name}; insufficient clear ground.", this);
        }
    }

    private static float InitialEdgeStrength(Vector2 unitPoint)
    {
        return Mathf.Clamp01(1f - 2f * Mathf.Min(unitPoint.x, 1f - unitPoint.x, unitPoint.y, 1f - unitPoint.y));
    }

    private static float InitialDensityWeight(float edgeStrength)
    {
        return Mathf.Lerp(0.08f, 1f, edgeStrength * edgeStrength);
    }

    private static FallingScrap.ScrapSize InitialScrapSize(float edgeStrength, float roll)
    {
        float edge = edgeStrength * edgeStrength;
        return roll < 0.02f + 0.18f * edge ? FallingScrap.ScrapSize.ShipWreck :
            roll < 0.08f + 0.38f * edge ? FallingScrap.ScrapSize.ShipAssembly :
            roll < 0.28f + 0.48f * edge ? FallingScrap.ScrapSize.Giant :
            roll < 0.8f + 0.2f * edge ? FallingScrap.ScrapSize.Large : FallingScrap.ScrapSize.Medium;
    }

    private static Vector3 HeavyFragmentDimensions(float size, HeavyFragmentShape shape)
    {
        switch (shape)
        {
            case HeavyFragmentShape.Wall: return new Vector3(size, size, size * 0.09f);
            case HeavyFragmentShape.Pillar: return new Vector3(ModuleBeamWidth, size, ModuleBeamWidth);
            default: return Vector3.one * size;
        }
    }

    private static Vector3Int AssemblyGridSize(ShipAssemblyShape shape)
    {
        if (shape == ShipAssemblyShape.Rectangular) return new Vector3Int(4, 2, 2);
        return shape == ShipAssemblyShape.Block ? new Vector3Int(2, 2, 2) : new Vector3Int(3, 2, 3);
    }

    private static Quaternion AssemblySpawnRotation(float uprightChance)
    {
        if (uprightChance <= 0f || (uprightChance < 1f && Random.value >= uprightChance)) return Random.rotation;
        float direction = Random.Range(0f, Mathf.PI * 2f);
        return Quaternion.AngleAxis(Random.Range(0f, 12f), new Vector3(Mathf.Cos(direction), 0f, Mathf.Sin(direction))) *
            Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
    }

    private static bool AssemblyHasCell(ShipAssemblyShape shape, Vector3Int cell)
    {
        Vector3Int size = AssemblyGridSize(shape);
        if (cell.x < 0 || cell.y < 0 || cell.z < 0 ||
            cell.x >= size.x || cell.y >= size.y || cell.z >= size.z)
            return false;
        return shape == ShipAssemblyShape.Block || shape == ShipAssemblyShape.Rectangular ||
               (shape == ShipAssemblyShape.LShape ? cell.x == 0 || cell.z == 0 : cell.x == 1 || cell.z == 1);
    }

    private static float AssemblyBevelWidth(Vector3 cellSize) =>
        Mathf.Min(cellSize.x, cellSize.y, cellSize.z) * 0.25f;

    private static void CreateShipAssembly(Transform parent, Material material, ShipAssemblyShape shape)
    {
        GameObject structure = new GameObject("Ship assembly");
        structure.transform.SetParent(parent, false);
        Vector3Int grid = AssemblyGridSize(shape);
        Vector3 cellScale = new Vector3(1f / grid.x, 1f / grid.y, 1f / grid.z);
        Vector3 roomSize = Vector3.Scale(parent.lossyScale, cellScale);
        int divisions = Mathf.Max(1, Mathf.RoundToInt(Mathf.Min(roomSize.x, roomSize.y, roomSize.z) / ModuleSize));
        Vector3Int moduleGrid = grid * divisions;
        Vector3 moduleScale = cellScale / divisions;
        var edges = new HashSet<(Vector3Int, int)>();
        for (int x = 0; x < grid.x; x++)
        for (int y = 0; y < grid.y; y++)
        for (int z = 0; z < grid.z; z++)
        {
            Vector3Int cell = new Vector3Int(x, y, z);
            if (!AssemblyHasCell(shape, cell))
                continue;
            for (int axis = 0; axis < 3; axis++)
            for (int direction = -1; direction <= 1; direction += 2)
            {
                Vector3Int normal = Vector3Int.zero;
                normal[axis] = direction;
                if (AssemblyHasCell(shape, cell + normal))
                {
                    if (direction > 0)
                    {
                        if (axis == 1)
                            CreateModularFace(structure.transform, cell, axis, direction, moduleGrid, moduleScale,
                                divisions, edges, material, "Deck", false, shape);
                        else
                        {
                            CreateAssemblyFaceFrames(structure.transform, cell, axis, direction, moduleGrid,
                                moduleScale, divisions, edges, material);
                            CreateAssemblyBulkhead(structure.transform, cell, axis, cellScale, material);
                        }
                    }
                    continue;
                }

                CreateModularFace(structure.transform, cell, axis, direction, moduleGrid, moduleScale,
                    divisions, edges, material, "Panel", true, shape);
            }
        }
        CreateFrameJunctions(structure.transform, material);
    }

    private static void CreateModularFace(Transform parent, Vector3Int room, int axis, int direction,
        Vector3Int grid, Vector3 cellScale, int divisions, HashSet<(Vector3Int, int)> edges,
        Material material, string name, bool inset, ShipAssemblyShape shape)
    {
        int a = (axis + 1) % 3, b = (axis + 2) % 3;
        Vector3 moduleSize = Vector3.Scale(parent.lossyScale, cellScale);
        CreateAssemblyFaceFrames(parent, room, axis, direction, grid, cellScale, divisions, edges, material);
        for (int x = 0; x < divisions; x++)
        for (int y = 0; y < divisions; y++)
        {
            Vector3Int cell = room * divisions;
            cell[a] += x;
            cell[b] += y;
            if (direction > 0) cell[axis] += divisions - 1;
            Vector3 position = (Vector3)cell + Vector3.one * 0.5f;
            position[axis] = cell[axis] + (direction > 0 ? 1f : 0f) -
                (inset ? direction * ModuleBeamWidth / moduleSize[axis] * 0.5f : 0f);
            if (axis == 1 && (name == "Deck" || direction < 0))
                position.y += ModuleBeamWidth / moduleSize.y * (1f - PanelThicknessRatio) * 0.5f;
            Vector3 size = Vector3.one;
            for (int i = 0; i < 3; i++)
            {
                if (i == axis) continue;
                int tile = i == a ? x : y;
                float low = tile == 0 ? ModuleBeamWidth / moduleSize[i] * 0.5f : 0f;
                float high = tile == divisions - 1 ? ModuleBeamWidth / moduleSize[i] * 0.5f : 0f;
                if (axis == 1 && (name == "Deck" || direction < 0))
                {
                    Vector3Int neighbor = room;
                    neighbor[i]--;
                    if (AssemblyHasCell(shape, neighbor)) low = 0f;
                    neighbor[i] += 2;
                    if (AssemblyHasCell(shape, neighbor)) high = 0f;
                }
                position[i] += (low - high) * 0.5f;
                size[i] -= low + high;
            }
            size[axis] = ModuleBeamWidth / moduleSize[axis] * PanelThicknessRatio;
            CreateMetalPart(parent, name, Vector3.Scale(position, cellScale) - Vector3.one * 0.5f,
                Vector3.Scale(size, cellScale), material);
        }
    }

    private static void CreateAssemblyFaceFrames(Transform parent, Vector3Int cell, int axis, int direction,
        Vector3Int grid, Vector3 cellScale, int divisions, HashSet<(Vector3Int, int)> edges, Material material)
    {
        int a = (axis + 1) % 3;
        int b = (axis + 2) % 3;
        Vector3Int face = cell * divisions;
        if (direction > 0) face[axis] += divisions;
        for (int side = 0; side <= 1; side++)
        for (int segment = 0; segment < divisions; segment++)
        {
            Vector3Int edgeA = face;
            edgeA[a] += segment;
            edgeA[b] += side * divisions;
            CreateAssemblyEdge(parent, edgeA, a, grid, cellScale, edges, material);
            Vector3Int edgeB = face;
            edgeB[b] += segment;
            edgeB[a] += side * divisions;
            CreateAssemblyEdge(parent, edgeB, b, grid, cellScale, edges, material);
        }
    }

    private static void CreateAssemblyBevels(Transform parent, Material material, ShipAssemblyShape shape)
    {
        Transform structure = parent.Find("Ship assembly");
        Vector3Int grid = AssemblyGridSize(shape);
        Vector3 scale = structure.lossyScale;
        Vector3 cellSize = new Vector3(scale.x / grid.x, scale.y / grid.y, scale.z / grid.z);
        float width = AssemblyBevelWidth(cellSize);
        var bevels = new List<AssemblyBevel>();
        for (int x = 0; x < grid.x; x++)
        for (int y = 0; y < grid.y; y++)
        for (int z = 0; z < grid.z; z++)
        {
            Vector3Int cell = new Vector3Int(x, y, z);
            if (!AssemblyHasCell(shape, cell)) continue;
            for (int a = 0; a < 3; a++)
            for (int b = a + 1; b < 3; b++)
            for (int da = -1; da <= 1; da += 2)
            for (int db = -1; db <= 1; db += 2)
            {
                Vector3Int offsetA = Vector3Int.zero, offsetB = Vector3Int.zero;
                offsetA[a] = da;
                offsetB[b] = db;
                bool hasA = AssemblyHasCell(shape, cell + offsetA);
                bool hasB = AssemblyHasCell(shape, cell + offsetB);
                bool diagonal = AssemblyHasCell(shape, cell + offsetA + offsetB);
                bool convex = !hasA && !hasB && !diagonal;
                bool concave = hasA && hasB && !diagonal;
                if (!convex && !concave) continue;
                Vector3 corner = Vector3.Scale((Vector3)cell + Vector3.one * 0.5f, cellSize) - scale * 0.5f;
                corner[a] += da * (cellSize[a] - ModuleBeamWidth) * 0.5f;
                corner[b] += db * (cellSize[b] - ModuleBeamWidth) * 0.5f;
                bevels.Add(new AssemblyBevel
                {
                    Corner = corner, AxisA = a, AxisB = b, Along = 3 - a - b,
                    DirectionA = da, DirectionB = db, Concave = concave
                });
            }
        }

        TrimAssemblyBevelEdges(structure, scale, cellSize, width, bevels);
        GameObject container = new GameObject("Exterior bevels");
        container.transform.SetParent(structure, false);
        container.transform.localScale = new Vector3(1f / scale.x, 1f / scale.y, 1f / scale.z);
        foreach (AssemblyBevel bevel in bevels)
        {
            float sign = bevel.Concave ? 1f : -1f;
            Vector3 offsetA = Vector3.zero, offsetB = Vector3.zero, normal = Vector3.zero;
            offsetA[bevel.AxisA] = sign * bevel.DirectionA * width;
            offsetB[bevel.AxisB] = sign * bevel.DirectionB * width;
            normal[bevel.AxisA] = bevel.DirectionA;
            normal[bevel.AxisB] = bevel.DirectionB;
            CreateFramedTile(container.transform, "Beveled tile",
                bevel.Corner + (offsetA + offsetB) * 0.5f,
                Quaternion.LookRotation(offsetB - offsetA, normal),
                new Vector3(cellSize[bevel.Along], ModuleBeamWidth, width * Mathf.Sqrt(2f)),
                ModuleBeamWidth, material);
        }
        foreach (Transform tile in container.transform)
        {
            var parts = new List<Transform>();
            foreach (Transform part in tile) parts.Add(part);
            foreach (Transform part in parts)
                ClipAssemblyCorners(part, structure, scale, cellSize, width, bevels, bevels[tile.GetSiblingIndex()]);
        }
        GameObject caps = new GameObject("Corner caps");
        caps.transform.SetParent(structure, false);
        caps.transform.localScale = container.transform.localScale;
        foreach (AssemblyBevel bevel in bevels)
        {
            if (!bevel.Concave) continue;
            foreach (int direction in new[] { -1, 1 })
            {
                float end = bevel.Corner[bevel.Along] + direction * (cellSize[bevel.Along] - ModuleBeamWidth) * 0.5f;
                if (!HasConcaveEnd(bevel, direction, end, cellSize, bevels)) continue;
                Vector3 center = bevel.Corner;
                center[bevel.Along] = end - direction * width;
                center[bevel.AxisA] += bevel.DirectionA * width * 0.5f;
                center[bevel.AxisB] += bevel.DirectionB * width * 0.5f;
                Vector3 dimensions = Vector3.one * width;
                dimensions[bevel.Along] = ModuleBeamWidth * PanelThicknessRatio;
                CreateMetalPart(caps.transform, "Panel", center, dimensions, material);
                Transform panel = caps.transform.GetChild(caps.transform.childCount - 1);
                Vector3 normal = Vector3.zero;
                normal[bevel.AxisA] = bevel.DirectionA;
                normal[bevel.AxisB] = bevel.DirectionB;
                ScrapMetalMesh.Clip(panel, new List<Plane> { new Plane(normal.normalized, 0f) });
            }
        }
    }

    private static bool HasConcaveEnd(AssemblyBevel corner, int direction, float end,
        Vector3 cellSize, List<AssemblyBevel> bevels)
    {
        bool atA = false, atB = false;
        foreach (AssemblyBevel bevel in bevels)
        {
            if (bevel.Concave || bevel.Along == corner.Along) continue;
            int axis = bevel.AxisA == corner.Along ? bevel.AxisB :
                bevel.AxisB == corner.Along ? bevel.AxisA : -1;
            if (axis < 0) continue;
            int endDirection = bevel.AxisA == corner.Along ? bevel.DirectionA : bevel.DirectionB;
            int sideDirection = bevel.AxisA == axis ? bevel.DirectionA : bevel.DirectionB;
            int expected = axis == corner.AxisA ? corner.DirectionA : corner.DirectionB;
            if (endDirection != direction || sideDirection != expected ||
                Mathf.Abs(bevel.Corner[corner.Along] - end) > 0.001f ||
                Mathf.Abs(bevel.Corner[axis] - corner.Corner[axis]) > 0.001f ||
                Mathf.Abs(bevel.Corner[bevel.Along] - corner.Corner[bevel.Along]) >
                cellSize[bevel.Along] * 0.5f + ModuleBeamWidth) continue;
            if (axis == corner.AxisA) atA = true; else atB = true;
        }
        return atA && atB;
    }

    private static void TrimAssemblyBevelEdges(Transform structure, Vector3 scale, Vector3 cellSize,
        float width, List<AssemblyBevel> bevels)
    {
        for (int i = structure.childCount - 1; i >= 0; i--)
        {
            Transform part = structure.GetChild(i);
            if (part.name != "Panel" && part.name != "Deck" && part.name != "Frame" &&
                part.name != "Junction" && part.name != "Bulkhead" && part.name != "Door frame") continue;
            Vector3 center = Vector3.Scale(part.localPosition, scale);
            Vector3 size = Vector3.Scale(part.localScale, scale);
            bool panel = part.name == "Panel" || part.name == "Deck" || part.name == "Bulkhead";
            int axis = panel
                ? (size.x <= size.y && size.x <= size.z ? 0 : size.y <= size.z ? 1 : 2)
                : (size.x >= size.y && size.x >= size.z ? 0 : size.y >= size.z ? 1 : 2);
            bool remove = false, changed = false;
            foreach (AssemblyBevel bevel in bevels)
            {
                if (Mathf.Abs(center[bevel.Along] - bevel.Corner[bevel.Along]) >=
                    cellSize[bevel.Along] * 0.5f - 0.001f) continue;
                float tolerance = ModuleBeamWidth * 0.51f + 0.01f;
                bool atA = Mathf.Abs(center[bevel.AxisA] - bevel.Corner[bevel.AxisA]) <= tolerance;
                bool atB = Mathf.Abs(center[bevel.AxisB] - bevel.Corner[bevel.AxisB]) <= tolerance;
                if ((part.name == "Junction" || (!panel && axis == bevel.Along)) && atA && atB)
                {
                    remove = true;
                    break;
                }
                if (part.name == "Junction") continue;
                int normal = axis == bevel.AxisA ? bevel.AxisA : axis == bevel.AxisB ? bevel.AxisB : -1;
                if (!panel)
                    normal = axis == bevel.AxisA ? bevel.AxisB : axis == bevel.AxisB ? bevel.AxisA : -1;
                if (normal < 0 || Mathf.Abs(center[normal] - bevel.Corner[normal]) > tolerance) continue;
                int tangent = normal == bevel.AxisA ? bevel.AxisB : bevel.AxisA;
                int direction = tangent == bevel.AxisA ? bevel.DirectionA : bevel.DirectionB;
                float low = center[tangent] - size[tangent] * 0.5f;
                float high = center[tangent] + size[tangent] * 0.5f;
                float edge = bevel.Corner[tangent];
                if (high < edge - width - tolerance || low > edge + width + tolerance) continue;
                bool keepPositive = bevel.Concave ? direction > 0 : direction < 0;
                float limit = edge + (keepPositive ? width : -width);
                if (keepPositive) low = Mathf.Max(low, limit);
                else high = Mathf.Min(high, limit);
                if (high - low <= 0.01f) { remove = true; break; }
                center[tangent] = (low + high) * 0.5f;
                size[tangent] = high - low;
                changed = true;
            }
            if (remove)
            {
                part.gameObject.SetActive(false);
                part.SetParent(null, true);
                UnityEngine.Rendering.CoreUtils.Destroy(part.gameObject);
            }
            else if (changed)
            {
                part.localPosition = new Vector3(center.x / scale.x, center.y / scale.y, center.z / scale.z);
                part.localScale = new Vector3(size.x / scale.x, size.y / scale.y, size.z / scale.z);
                ScrapMetalMesh.Apply(part);
            }
            if (!remove) ClipAssemblyCorners(part, structure, scale, cellSize, width, bevels);
        }
    }

    private static void ClipAssemblyCorners(Transform part, Transform structure, Vector3 scale,
        Vector3 cellSize, float width, List<AssemblyBevel> bevels, AssemblyBevel? tileBevel = null)
    {
        Vector3 center = Vector3.Scale(structure.InverseTransformPoint(part.position), scale);
        Quaternion rotation = Quaternion.Inverse(structure.rotation) * part.rotation;
        Vector3 size = part.lossyScale;
        Vector3 extents = (Abs(rotation * Vector3.right) * size.x +
            Abs(rotation * Vector3.up) * size.y + Abs(rotation * Vector3.forward) * size.z) * 0.5f;
        var planes = new List<Plane>();
        if (tileBevel.HasValue)
        {
            AssemblyBevel bevel = tileBevel.Value;
            foreach (int axis in new[] { bevel.AxisA, bevel.AxisB })
            for (int side = -1; side <= 1; side += 2)
            {
                int direction = axis == bevel.AxisA ? bevel.DirectionA : bevel.DirectionB;
                float tip = bevel.Corner[axis] + (bevel.Concave ? 1f : -1f) * direction * width;
                float limit = side < 0 ? Mathf.Min(bevel.Corner[axis], tip) : Mathf.Max(bevel.Corner[axis], tip);
                Vector3 normal = Vector3.zero;
                normal[axis] = side;
                planes.Add(new Plane(Quaternion.Inverse(rotation) * normal, side * (center[axis] - limit)));
            }
            if (bevel.Concave)
            {
                foreach (int direction in new[] { -1, 1 })
                {
                    float end = bevel.Corner[bevel.Along] + direction * (cellSize[bevel.Along] - ModuleBeamWidth) * 0.5f;
                    if (!HasConcaveEnd(bevel, direction, end, cellSize, bevels)) continue;
                    Vector3 normal = Vector3.zero;
                    normal[bevel.Along] = direction;
                    planes.Add(new Plane(Quaternion.Inverse(rotation) * normal,
                        direction * (center[bevel.Along] - end) + width));
                }
                ScrapMetalMesh.Clip(part, planes);
                return;
            }
        }
        foreach (AssemblyBevel bevel in bevels)
        {
            if (bevel.Concave) continue;
            float low = center[bevel.Along] - extents[bevel.Along];
            float high = center[bevel.Along] + extents[bevel.Along];
            float start = bevel.Corner[bevel.Along] - cellSize[bevel.Along] * 0.5f;
            float end = start + cellSize[bevel.Along];
            if (high <= start + 0.001f || low >= end - 0.001f) continue;
            Vector3 nearest = Vector3.Max(center - extents, Vector3.Min(bevel.Corner, center + extents));
            if (Mathf.Abs(nearest[bevel.AxisA] - bevel.Corner[bevel.AxisA]) > width + ModuleBeamWidth ||
                Mathf.Abs(nearest[bevel.AxisB] - bevel.Corner[bevel.AxisB]) > width + ModuleBeamWidth) continue;
            Vector3 normal = Vector3.zero;
            normal[bevel.AxisA] = bevel.DirectionA;
            normal[bevel.AxisB] = bevel.DirectionB;
            // A bevel's own thickness remains intact; adjacent bevels miter its ends.
            if (Mathf.Abs(Vector3.Dot(rotation * Vector3.up, normal.normalized)) > 0.999f) continue;
            planes.Add(new Plane(Quaternion.Inverse(rotation) * normal.normalized,
                (Vector3.Dot(normal, center - bevel.Corner) + width) / normal.magnitude));
        }
        if (planes.Count > 0) ScrapMetalMesh.Clip(part, planes);

        Vector3 Abs(Vector3 value) => new Vector3(Mathf.Abs(value.x), Mathf.Abs(value.y), Mathf.Abs(value.z));
    }

    private static void CreateAssemblyRamp(Transform parent, Material material, ShipAssemblyShape shape)
    {
        Vector3Int grid = AssemblyGridSize(shape);
        Vector3 cellScale = new Vector3(1f / grid.x, 1f / grid.y, 1f / grid.z);
        Vector3Int cell = shape == ShipAssemblyShape.Cross ? new Vector3Int(0, 0, 1) : Vector3Int.zero;
        Transform structure = parent.Find("Ship assembly");
        GameObject section = new GameObject("Ramp section");
        section.transform.SetParent(structure, false);
        section.transform.localPosition = Vector3.Scale((Vector3)cell + Vector3.one * 0.5f, cellScale) - Vector3.one * 0.5f;
        Vector3 scale = structure.lossyScale;
        // Cancel the assembly scale before rotating tiles, so their colliders do not shear.
        section.transform.localScale = new Vector3(1f / scale.x, 1f / scale.y, 1f / scale.z);
        Vector3 cellSize = Vector3.Scale(scale, cellScale);
        float thickness = ModuleBeamWidth;
        float beam = ModuleBeamWidth;
        float width = cellSize.x * 0.28f;
        float run = cellSize.z * 0.55f;
        float rise = cellSize.y * 0.25f;
        float landingLength = cellSize.z * 0.25f;
        float x = -cellSize.x * 0.5f + thickness + width * 0.5f + 0.1f;
        float startZ = -cellSize.z * 0.4f;
        float floor = -cellSize.y * 0.5f + thickness;
        Quaternion slope = Quaternion.Euler(-Mathf.Atan2(rise, run) * Mathf.Rad2Deg, 0f, 0f);
        Vector3 surfaceCenter = new Vector3(x, floor + rise * 0.5f, startZ + run * 0.5f);
        CreateFramedTile(section.transform, "Ramp tile",
            surfaceCenter - slope * Vector3.up * (thickness * PanelThicknessRatio * 0.5f),
            slope, new Vector3(width, thickness, Mathf.Sqrt(run * run + rise * rise)), beam, material);
        CreateFramedTile(section.transform, "Landing tile",
            new Vector3(x, floor + rise - thickness * PanelThicknessRatio * 0.5f, startZ + run + landingLength * 0.5f),
            Quaternion.identity, new Vector3(width, thickness, landingLength), beam, material);
    }

    private static void CreateInteriorSlopedRoof(Transform parent, Material material, ShipAssemblyShape shape)
    {
        Vector3Int grid = AssemblyGridSize(shape);
        var candidates = new List<(Vector3Int cell, int axis, int direction)>();
        for (int x = 0; x < grid.x; x++)
        for (int z = 0; z < grid.z; z++)
        {
            Vector3Int cell = new Vector3Int(x, grid.y - 1, z);
            if (!AssemblyHasCell(shape, cell)) continue;
            for (int axis = 0; axis <= 2; axis += 2)
            for (int direction = -1; direction <= 1; direction += 2)
            {
                Vector3Int neighbor = cell;
                neighbor[axis] += direction;
                if (!AssemblyHasCell(shape, neighbor))
                    candidates.Add((cell, axis, direction));
            }
        }
        if (candidates.Count == 0) return;
        var selected = candidates[Random.Range(0, candidates.Count)];
        Transform structure = parent.Find("Ship assembly");
        Vector3 scale = structure.lossyScale;
        Vector3 cellScale = new Vector3(1f / grid.x, 1f / grid.y, 1f / grid.z);
        Vector3 cellSize = Vector3.Scale(scale, cellScale);
        Vector3 localCenter = Vector3.Scale((Vector3)selected.cell + Vector3.one * 0.5f, cellScale) - Vector3.one * 0.5f;
        int widthAxis = selected.axis == 0 ? 2 : 0;
        float run = Mathf.Min(cellSize[selected.axis], cellSize.y) * 0.5f;
        float rise = run;
        float face = selected.direction * (cellSize[selected.axis] - ModuleBeamWidth) * 0.5f;
        float top = (cellSize.y - ModuleBeamWidth) * 0.5f - AssemblyBevelWidth(cellSize);
        GameObject section = new GameObject("Interior sloped roof");
        section.transform.SetParent(structure, false);
        section.transform.localPosition = localCenter;
        section.transform.localScale = new Vector3(1f / scale.x, 1f / scale.y, 1f / scale.z);
        float slopeDirection = -selected.direction;
        float yaw = selected.axis == 0 ? slopeDirection * 90f : slopeDirection > 0f ? 0f : 180f;
        Quaternion rotation = Quaternion.Euler(0f, yaw, 0f) *
            Quaternion.Euler(45f, 0f, 0f);
        Vector3 position = Vector3.up * (top - rise * 0.5f);
        position[selected.axis] = face - selected.direction * run * 0.5f;
        CreateFramedTile(section.transform, "Roof tile",
            position, rotation, new Vector3(cellSize[widthAxis] - ModuleBeamWidth, ModuleBeamWidth, Mathf.Sqrt(run * run + rise * rise)),
            ModuleBeamWidth, material);
    }

    private static void CreateFramedTile(Transform parent, string name, Vector3 position, Quaternion rotation,
        Vector3 dimensions, float beam, Material material)
    {
        GameObject tile = new GameObject(name);
        tile.transform.SetParent(parent, false);
        tile.transform.SetLocalPositionAndRotation(position, rotation);
        CreateHallwayPart(tile.transform, "Panel", Vector3.zero,
            new Vector3(dimensions.x - beam * 2f, dimensions.y, dimensions.z - beam * 2f), material, 1);
        for (int side = -1; side <= 1; side += 2)
        {
            CreateHallwayPart(tile.transform, "Frame", Vector3.right * (side * (dimensions.x - beam) * 0.5f),
                new Vector3(beam, dimensions.y, dimensions.z), material);
            CreateHallwayPart(tile.transform, "Frame", Vector3.forward * (side * (dimensions.z - beam) * 0.5f),
                new Vector3(dimensions.x - beam * 2f, dimensions.y, beam), material);
        }
        CreateFrameJunctions(tile.transform, material, true);
    }

    private static void CreateAssemblyBulkhead(Transform parent, Vector3Int cell, int axis,
        Vector3 cellScale, Material material)
    {
        Vector3 center = (Vector3)cell + Vector3.one * 0.5f;
        center[axis] += 0.5f;
        Vector3 size = Vector3.one;
        Vector3 roomSize = Vector3.Scale(parent.lossyScale, cellScale);
        float beam = Mathf.Min(BeamRatio, ModuleBeamWidth / Mathf.Min(roomSize.x, roomSize.y, roomSize.z));
        size[axis] = beam;
        if (axis == 1)
        {
            CreateHallwayPart(parent, "Deck", Vector3.Scale(center, cellScale) - Vector3.one * 0.5f,
                Vector3.Scale(size, cellScale), material, axis);
            return;
        }
        int widthAxis = axis == 0 ? 2 : 0;
        for (int side = -1; side <= 1; side += 2)
        {
            Vector3 position = center;
            position[widthAxis] += side * 0.34f;
            Vector3 slab = size;
            slab[widthAxis] = 0.32f;
            CreateHallwayPart(parent, "Bulkhead", Vector3.Scale(position, cellScale) - Vector3.one * 0.5f,
                Vector3.Scale(slab, cellScale), material, axis);
        }
        center.y += 0.35f;
        size.y = 0.3f;
        size[widthAxis] = 0.36f;
        CreateHallwayPart(parent, "Bulkhead", Vector3.Scale(center, cellScale) - Vector3.one * 0.5f,
            Vector3.Scale(size, cellScale), material, axis);
        center.y -= 0.35f;
        size.y = 1f;
        size[widthAxis] = beam;
        for (int side = -1; side <= 1; side += 2)
        {
            Vector3 position = center;
            position[widthAxis] += side * 0.18f;
            CreateHallwayPart(parent, "Door frame", Vector3.Scale(position, cellScale) - Vector3.one * 0.5f,
                Vector3.Scale(size, cellScale), material);
        }
        center.y += 0.2f;
        size.y = beam;
        size[widthAxis] = 0.36f;
        CreateHallwayPart(parent, "Door frame", Vector3.Scale(center, cellScale) - Vector3.one * 0.5f,
            Vector3.Scale(size, cellScale), material);
    }

    private static void ConfigureAssemblyCollision(FallingScrap fragment, ShipAssemblyShape shape)
    {
        Vector3Int grid = AssemblyGridSize(shape);
        Vector3 cellScale = new Vector3(1f / grid.x, 1f / grid.y, 1f / grid.z);
        var centers = new List<Vector3>();
        fragment.GetComponent<Collider>().enabled = false;
        for (int x = 0; x < grid.x; x++)
        for (int y = 0; y < grid.y; y++)
        for (int z = 0; z < grid.z; z++)
        {
            Vector3Int cell = new Vector3Int(x, y, z);
            if (!AssemblyHasCell(shape, cell))
                continue;
            Vector3 center = Vector3.Scale((Vector3)cell + Vector3.one * 0.5f, cellScale) - Vector3.one * 0.5f;
            BoxCollider collider = fragment.gameObject.AddComponent<BoxCollider>();
            collider.center = center;
            collider.size = cellScale;
            collider.isTrigger = true;
            centers.Add(Vector3.Scale(center, fragment.transform.localScale));
        }
        Vector3 cellDimensions = Vector3.Scale(cellScale, fragment.transform.localScale);
        float padding = shape == ShipAssemblyShape.LShape || shape == ShipAssemblyShape.Cross
            ? AssemblyBevelWidth(cellDimensions) + ModuleBeamWidth : 0f;
        fragment.SetCollisionBoxes(centers.ToArray(), cellDimensions, padding);
    }

    private static void CreateAssemblyEdge(Transform parent, Vector3Int start, int axis, Vector3Int grid,
        Vector3 cellScale, HashSet<(Vector3Int, int)> edges, Material material)
    {
        if (!edges.Add((start, axis)))
            return;
        Vector3 position = start;
        position[axis] += 0.5f;
        Vector3 worldSpan = Vector3.Scale(parent.lossyScale, cellScale);
        Vector3 size = new Vector3(ModuleBeamWidth / worldSpan.x, ModuleBeamWidth / worldSpan.y,
            ModuleBeamWidth / worldSpan.z);
        for (int i = 0; i < 3; i++)
        {
            if (i == axis) continue;
            if (start[i] == 0) position[i] += size[i] * 0.5f;
            else if (start[i] == grid[i]) position[i] -= size[i] * 0.5f;
        }
        size[axis] = 1f;
        CreateHallwayPart(parent, "Frame", Vector3.Scale(position, cellScale) - Vector3.one * 0.5f,
            Vector3.Scale(size, cellScale), material);
    }

    private static void CreateHallway(Transform parent, bool corner, Material material, bool damaged)
    {
        GameObject structure = new GameObject("Hallway structure");
        structure.transform.SetParent(parent, false);
        parent = structure.transform;
        const float edge = 0.455f;
        const float beam = 0.09f;
        const float panel = BeamRatio;
        float wallCenter = 0.5f - panel * 0.5f;
        const float inside = 1f - 2f * beam;

        for (int a = -1; a <= 1; a += 2)
        for (int b = -1; b <= 1; b += 2)
        {
            if (damaged && a == 1 && b == 1)
                continue;
            CreateHallwayPart(parent, "Frame", new Vector3(0f, a * edge, b * edge),
                new Vector3(1f, beam, beam), material);
            CreateHallwayPart(parent, "Frame", new Vector3(a * edge, 0f, b * edge),
                new Vector3(beam, 1f, beam), material);
            CreateHallwayPart(parent, "Frame", new Vector3(a * edge, b * edge, 0f),
                new Vector3(beam, beam, 1f), material);
        }

        CreateHallwayPart(parent, "Floor", new Vector3(0f, -wallCenter, 0f),
            new Vector3(inside, panel, inside), material, 1);
        if (!damaged)
            CreateHallwayPart(parent, "Ceiling", new Vector3(0f, wallCenter, 0f),
                new Vector3(inside, panel, inside), material, 1);
        CreateHallwayPart(parent, "Left wall", new Vector3(-wallCenter, 0f, 0f),
            new Vector3(panel, inside, inside), material, 0);
        if (corner)
            CreateHallwayPart(parent, "Back wall", new Vector3(0f, 0f, -wallCenter),
                new Vector3(inside, inside, panel), material, 2);
        else
            CreateHallwayPart(parent, "Right wall", new Vector3(wallCenter, 0f, 0f),
                new Vector3(panel, inside, inside), material, 0);
        CreateFrameJunctions(parent, material);
    }

    private static void CreateFrameJunctions(Transform parent, Material material, bool flush = false)
    {
        var beams = new List<(Vector3 center, Vector3 size, int axis)>();
        Vector3 worldScale = parent.lossyScale;
        foreach (Transform part in parent)
        {
            if (part.name != "Frame" && part.name != "Door frame") continue;
            Vector3 size = part.localScale;
            Vector3 worldSize = Vector3.Scale(size, worldScale);
            int axis = worldSize.x >= worldSize.y && worldSize.x >= worldSize.z ? 0 : worldSize.y >= worldSize.z ? 1 : 2;
            beams.Add((part.localPosition, size, axis));
        }
        var junctions = new HashSet<Vector3Int>();
        for (int a = 0; a < beams.Count; a++)
        for (int b = a + 1; b < beams.Count; b++)
        {
            var first = beams[a];
            var second = beams[b];
            Vector3 low = Vector3.Max(first.center - first.size * 0.5f, second.center - second.size * 0.5f);
            Vector3 high = Vector3.Min(first.center + first.size * 0.5f, second.center + second.size * 0.5f);
            Vector3 overlap = high - low;
            if (overlap.x < -0.00001f || overlap.y < -0.00001f || overlap.z < -0.00001f) continue;
            if (first.axis == second.axis) continue;
            Vector3 position = (low + high) * 0.5f;
            float width = 0f;
            for (int axis = 0; axis < 3; axis++)
            {
                if (first.axis != axis && second.axis != axis)
                    position[axis] = (first.center[axis] + second.center[axis]) * 0.5f;
                else if (first.axis != axis) position[axis] = first.center[axis];
                else if (second.axis != axis) position[axis] = second.center[axis];
                if (first.axis != axis) width = Mathf.Max(width, first.size[axis] * worldScale[axis]);
                if (second.axis != axis) width = Mathf.Max(width, second.size[axis] * worldScale[axis]);
            }
            Vector3Int key = new Vector3Int(Mathf.RoundToInt(position.x * 10000f),
                Mathf.RoundToInt(position.y * 10000f), Mathf.RoundToInt(position.z * 10000f));
            if (!junctions.Add(key)) continue;
            float side = width * (flush ? 1f : 1.35f);
            CreateHallwayPart(parent, "Junction", position,
                new Vector3(side / worldScale.x, side / worldScale.y, side / worldScale.z), material);
        }
    }

    private static void CreateHallwayPart(Transform parent, string name, Vector3 position, Vector3 scale,
        Material material, int panelAxis = -1)
    {
        if (panelAxis >= 0) scale[panelAxis] *= PanelThicknessRatio;
        Vector3 world = Vector3.Scale(scale, parent.lossyScale);
        int a = panelAxis >= 0 ? (panelAxis + 1) % 3 : 0;
        int b = panelAxis >= 0 ? (panelAxis + 2) % 3 : 1;
        if (panelAxis < 0)
            a = world.x >= world.y && world.x >= world.z ? 0 : world.y >= world.z ? 1 : 2;
        bool beam = name == "Frame" || name == "Door frame";
        if (beam)
            for (int axis = 0; axis < 3; axis++)
                if (axis != a) scale[axis] = ModuleBeamWidth / parent.lossyScale[axis];
        int columns = panelAxis >= 0 ? Mathf.Max(2, Mathf.CeilToInt((world[a] - 0.001f) / ModuleSize)) :
            beam ? Mathf.Max(1, Mathf.CeilToInt((world[a] - 0.001f) / ModuleSize)) : 1;
        int rows = panelAxis >= 0 ? Mathf.Max(2, Mathf.CeilToInt((world[b] - 0.001f) / ModuleSize)) : 1;
        for (int x = 0; x < columns; x++)
        for (int y = 0; y < rows; y++)
        {
            Vector3 tile = scale;
            Vector3 center = position;
            tile[a] = scale[a] / columns;
            center[a] += -scale[a] * 0.5f + scale[a] * (x + 0.5f) / columns;
            if (panelAxis >= 0)
            {
                tile[b] = scale[b] / rows;
                center[b] += -scale[b] * 0.5f + scale[b] * (y + 0.5f) / rows;
            }
            CreateMetalPart(parent, name, center, tile, material);
        }
    }

    private static void CreateMetalPart(Transform parent, string name, Vector3 position, Vector3 scale, Material material)
    {
        GameObject part = GameObject.CreatePrimitive(PrimitiveType.Cube);
        part.name = name;
        part.transform.SetParent(parent, false);
        part.transform.localPosition = position;
        part.transform.localScale = scale;
        part.GetComponent<Renderer>().sharedMaterial = material;
        ScrapMetalMesh.Apply(part.transform);
        part.GetComponent<Collider>().enabled = false;
    }

    private void OnDestroy()
    {
        if (generatedMaterial != null)
            Destroy(generatedMaterial);
        if (generatedEffectsMaterial != null)
            Destroy(generatedEffectsMaterial);
    }
}