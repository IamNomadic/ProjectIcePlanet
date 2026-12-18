using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Terrain), typeof(TerrainCollider))]
public class ScrapImpactTerrain : MonoBehaviour
{
    private Terrain terrain;
    private TerrainCollider terrainCollider;
    private TerrainData originalData;
    private TerrainData runtimeData;
    private float loweredBy;

    public void CreateCrater(Vector3 worldPosition, float radius, float depth)
    {
        CreateCraterAcrossTerrains(worldPosition, radius, depth);
    }

    public static Terrain FindTerrain(Vector3 worldPosition)
    {
        foreach (Terrain candidate in Terrain.activeTerrains)
        {
            if (candidate.terrainData == null) continue;
            Vector3 origin = candidate.transform.position;
            Vector3 size = candidate.terrainData.size;
            if (worldPosition.x >= origin.x && worldPosition.x <= origin.x + size.x &&
                worldPosition.z >= origin.z && worldPosition.z <= origin.z + size.z)
                return candidate;
        }
        return null;
    }

    public static float SurfaceHeight(Vector3 worldPosition, Terrain fallback)
    {
        Terrain surface = FindTerrain(worldPosition);
        if (surface == null) surface = fallback;
        return surface.SampleHeight(worldPosition) + surface.transform.position.y;
    }

    public static bool CreateCraterAcrossTerrains(Vector3 worldPosition, float radius, float depth)
    {
        if (radius <= 0f || depth <= 0f || float.IsNaN(radius) || float.IsInfinity(radius) ||
            float.IsNaN(depth) || float.IsInfinity(depth) ||
            float.IsNaN(worldPosition.x) || float.IsInfinity(worldPosition.x) ||
            float.IsNaN(worldPosition.y) || float.IsInfinity(worldPosition.y) ||
            float.IsNaN(worldPosition.z) || float.IsInfinity(worldPosition.z))
        {
            Debug.LogError("Scrap craters require a finite position and a positive, finite radius and depth.");
            return false;
        }
        Terrain centerTerrain = FindTerrain(worldPosition);
        if (centerTerrain != null)
        {
            TerrainData data = centerTerrain.terrainData;
            radius = Mathf.Max(radius, 1.1f * Mathf.Max(data.size.x, data.size.z) / (data.heightmapResolution - 1));
        }
        var affected = new List<Terrain>();
        foreach (Terrain candidate in Terrain.activeTerrains)
        {
            TerrainData data = candidate.terrainData;
            if (data == null) continue;
            Vector3 origin = candidate.transform.position;
            float dx = worldPosition.x - Mathf.Clamp(worldPosition.x, origin.x, origin.x + data.size.x);
            float dz = worldPosition.z - Mathf.Clamp(worldPosition.z, origin.z, origin.z + data.size.z);
            if (dx * dx + dz * dz > radius * radius) continue;
            TerrainCollider collider = candidate.GetComponent<TerrainCollider>();
            ScrapImpactTerrain existing = candidate.GetComponent<ScrapImpactTerrain>();
            if (collider == null || collider.terrainData != data ||
                (existing != null && existing.runtimeData != null && existing.runtimeData != data))
            {
                Debug.LogError("Cannot create a scrap crater: terrain and collider must share the active terrain data.", candidate);
                return false;
            }
            affected.Add(candidate);
        }
        if (affected.Count == 0)
        {
            Debug.LogWarning("Scrap crater did not overlap any active terrain.");
            return false;
        }
        foreach (Terrain candidate in affected)
        {
            ScrapImpactTerrain crater = candidate.GetComponent<ScrapImpactTerrain>();
            if (crater == null) crater = candidate.gameObject.AddComponent<ScrapImpactTerrain>();
            crater.ApplyCrater(worldPosition, radius, depth);
        }
        for (int a = 0; a < affected.Count; a++)
        for (int b = a + 1; b < affected.Count; b++)
            MatchSharedEdge(affected[a], affected[b], worldPosition, radius);
        foreach (Terrain candidate in affected) candidate.Flush();
        Physics.SyncTransforms();
        return true;
    }

    private void ApplyCrater(Vector3 worldPosition, float radius, float depth)
    {
        if (runtimeData == null)
        {
            terrain = GetComponent<Terrain>();
            terrainCollider = GetComponent<TerrainCollider>();
            originalData = terrain.terrainData;
            runtimeData = Instantiate(originalData);
            runtimeData.name = originalData.name + " (Scrap Impacts)";
            terrain.terrainData = runtimeData;
            terrainCollider.terrainData = runtimeData;
        }

        Vector3 local = worldPosition - terrain.transform.position;
        Vector3 size = runtimeData.size;
        int resolution = runtimeData.heightmapResolution;
        float gridX = size.x / (resolution - 1);
        float gridZ = size.z / (resolution - 1);
        int minX = Mathf.Clamp(Mathf.FloorToInt((local.x - radius) / gridX), 0, resolution - 1);
        int maxX = Mathf.Clamp(Mathf.CeilToInt((local.x + radius) / gridX), 0, resolution - 1);
        int minZ = Mathf.Clamp(Mathf.FloorToInt((local.z - radius) / gridZ), 0, resolution - 1);
        int maxZ = Mathf.Clamp(Mathf.CeilToInt((local.z + radius) / gridZ), 0, resolution - 1);
        int width = maxX - minX + 1;
        int height = maxZ - minZ + 1;
        float[,] heights = runtimeData.GetHeights(minX, minZ, width, height);
        float minimum = 0f;
        for (int z = 0; z < height; z++)
        for (int x = 0; x < width; x++)
            minimum = Mathf.Min(minimum, heights[z, x] * size.y -
                depth * CraterWeight((minX + x) * gridX - local.x, (minZ + z) * gridZ - local.z, radius));
        if (minimum < 0f)
        {
            LowerTerrainBase(-minimum + depth);
            size = runtimeData.size;
            heights = runtimeData.GetHeights(minX, minZ, width, height);
        }
        for (int z = 0; z < height; z++)
        for (int x = 0; x < width; x++)
        {
            float dx = (minX + x) * gridX - local.x;
            float dz = (minZ + z) * gridZ - local.z;
            heights[z, x] = Mathf.Clamp01(heights[z, x] - depth * CraterWeight(dx, dz, radius) / size.y);
        }

        // Enemy navigation is paused; do not rebuild or carve the NavMesh on each impact.
        runtimeData.SetHeights(minX, minZ, heights);
    }

    private static float CraterWeight(float dx, float dz, float radius)
    {
        float bowl = Mathf.Max(0f, 1f - (dx * dx + dz * dz) / (radius * radius));
        return bowl * bowl;
    }

    private void LowerTerrainBase(float distance)
    {
        // Heightmaps cannot store negative heights. Extend the clone downward without moving the existing surface.
        int resolution = runtimeData.heightmapResolution;
        float[,] heights = runtimeData.GetHeights(0, 0, resolution, resolution);
        Vector3 size = runtimeData.size;
        float oldHeight = size.y;
        size.y += distance;
        for (int z = 0; z < resolution; z++)
        for (int x = 0; x < resolution; x++)
            heights[z, x] = (heights[z, x] * oldHeight + distance) / size.y;
        TreeInstance[] trees = runtimeData.treeInstances;
        for (int i = 0; i < trees.Length; i++)
        {
            Vector3 position = trees[i].position;
            position.y = (position.y * oldHeight + distance) / size.y;
            trees[i].position = position;
        }
        runtimeData.size = size;
        runtimeData.treeInstances = trees;
        MoveTerrainBase(terrain.transform.position.y - distance);
        loweredBy += distance;
        runtimeData.SetHeights(0, 0, heights);
    }

    private void MoveTerrainBase(float height)
    {
        Transform root = terrain.transform;
        var children = new Transform[root.childCount];
        var positions = new Vector3[root.childCount];
        for (int i = 0; i < children.Length; i++)
        {
            children[i] = root.GetChild(i);
            positions[i] = children[i].position;
        }
        Vector3 position = root.position;
        position.y = height;
        root.position = position;
        for (int i = 0; i < children.Length; i++)
            if (children[i] != null) children[i].position = positions[i];
    }

    private static void MatchSharedEdge(Terrain a, Terrain b, Vector3 center, float radius)
    {
        Vector3 pa = a.transform.position, pb = b.transform.position;
        Vector3 sa = a.terrainData.size, sb = b.terrainData.size;
        int normal;
        float seam;
        if (Mathf.Abs(pa.x + sa.x - pb.x) < 0.01f || Mathf.Abs(pb.x + sb.x - pa.x) < 0.01f)
        {
            normal = 0;
            seam = Mathf.Max(pa.x, pb.x);
        }
        else if (Mathf.Abs(pa.z + sa.z - pb.z) < 0.01f || Mathf.Abs(pb.z + sb.z - pa.z) < 0.01f)
        {
            normal = 2;
            seam = Mathf.Max(pa.z, pb.z);
        }
        else return;
        int along = normal == 0 ? 2 : 0;
        float low = Mathf.Max(pa[along], pb[along]);
        float high = Mathf.Min(pa[along] + sa[along], pb[along] + sb[along]);
        float perpendicular = seam - center[normal];
        if (high <= low || Mathf.Abs(perpendicular) >= radius) return;
        float spacingA = sa[along] / (a.terrainData.heightmapResolution - 1);
        float spacingB = sb[along] / (b.terrainData.heightmapResolution - 1);
        Terrain source = spacingA >= spacingB ? a : b;
        Terrain target = source == a ? b : a;
        float padding = Mathf.Max(spacingA, spacingB);
        float span = Mathf.Sqrt(radius * radius - perpendicular * perpendicular) + padding;
        low = Mathf.Max(low, center[along] - span);
        high = Mathf.Min(high, center[along] + span);
        if (high < low) return;
        TerrainData data = target.terrainData;
        Vector3 origin = target.transform.position;
        float spacing = data.size[along] / (data.heightmapResolution - 1);
        int first = Mathf.Clamp(Mathf.FloorToInt((low - origin[along]) / spacing), 0, data.heightmapResolution - 1);
        int last = Mathf.Clamp(Mathf.CeilToInt((high - origin[along]) / spacing), 0, data.heightmapResolution - 1);
        int edge = Mathf.Abs(seam - origin[normal]) < 0.01f ? 0 : data.heightmapResolution - 1;
        int x = normal == 0 ? edge : first, z = normal == 0 ? first : edge;
        float[,] heights = data.GetHeights(x, z, normal == 0 ? 1 : last - first + 1,
            normal == 0 ? last - first + 1 : 1);
        for (int i = first; i <= last; i++)
        {
            Vector3 point = center;
            point[normal] = seam;
            point[along] = origin[along] + i * spacing;
            float height = source.SampleHeight(point) + source.transform.position.y;
            float normalized = Mathf.Clamp01((height - origin.y) / data.size.y);
            if (normal == 0) heights[i - first, 0] = normalized;
            else heights[0, i - first] = normalized;
        }
        data.SetHeights(x, z, heights);
    }

    private void OnDestroy()
    {
        if (runtimeData == null) return;
        if (terrain != null && terrain.terrainData == runtimeData)
        {
            terrain.terrainData = originalData;
            if (loweredBy > 0f) MoveTerrainBase(terrain.transform.position.y + loweredBy);
        }
        if (terrainCollider != null && terrainCollider.terrainData == runtimeData)
            terrainCollider.terrainData = originalData;
        UnityEngine.Rendering.CoreUtils.Destroy(runtimeData);
    }
}