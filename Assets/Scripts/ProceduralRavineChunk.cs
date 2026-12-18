using UnityEngine;
using System.Collections.Generic;

[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider))]
public class ProceduralRavineChunk : MonoBehaviour
{
    private Mesh chunkMesh;
    private MeshCollider meshCollider;
    
    private Vector3[] vertices;
    private Vector2[] uvs;

    private List<GameObject> activePillars = new List<GameObject>();
    private List<GameObject> activeWalls = new List<GameObject>();
    private List<GameObject> activeFloors = new List<GameObject>();
    private List<GameObject> activeLedges = new List<GameObject>();
    private List<GameObject> activeRamps = new List<GameObject>();
    private List<Bounds> occupiedSpaces = new List<Bounds>();

    public void Initialize(ProceduralTerrainManager s)
    {
        chunkMesh = new Mesh();
        chunkMesh.MarkDynamic(); 
        
        GetComponent<MeshFilter>().sharedMesh = chunkMesh;
        meshCollider = GetComponent<MeshCollider>();

        int totalVertices = (s.xResolution + 1) * (s.zResolution + 1);
        vertices = new Vector3[totalVertices];
        uvs = new Vector2[totalVertices];
    }

    public void GenerateChunk(ProceduralTerrainManager s, float startZ)
    {
        occupiedSpaces.Clear();

        int xRes = s.xResolution;
        int zRes = s.zResolution;
        
        for (int i = 0, z = 0; z <= zRes; z++)
        {
            float zPos = Mathf.Lerp(0, s.chunkLength, (float)z / zRes);
            float worldZ = startZ + zPos;
            
            float bendOffset = GetBendOffset(worldZ, s);
            float floorY = GetFloorY(worldZ, s);

            CalculateZones(worldZ, s, out float z1, out float z2, out float z3, out float z4, out float z5, out float z6, out float z7, out float lh, out float mh, out float uh, out float dwh);

            float rowHalfWidth = Mathf.Max(s.chunkWidth / 2f, z7 + 60f);

            for (int x = 0; x <= xRes; x++)
            {
                float t = (float)x / xRes;
                float baseLocalX = GetWarpedLocalX(t, z1, z2, z3, z4, z5, z6, z7, rowHalfWidth);
                float finalXPos = baseLocalX + bendOffset;
                
                float wallProfileHeight = GetHeightForX(baseLocalX, finalXPos, worldZ, z1, z2, z3, z4, z5, z6, z7, lh, mh, uh, dwh, s);
                float finalYPos = wallProfileHeight + floorY;
                
                vertices[i] = new Vector3(finalXPos, finalYPos, zPos);
                uvs[i] = new Vector2(baseLocalX, worldZ) * 0.1f; 
                i++;
            }
        }

        chunkMesh.Clear();
        chunkMesh.vertices = vertices;
        chunkMesh.triangles = s.cachedTriangles; 
        chunkMesh.uv = uvs;
        chunkMesh.RecalculateNormals();
        chunkMesh.RecalculateBounds();
        
        meshCollider.sharedMesh = null; 
        meshCollider.sharedMesh = chunkMesh;
    }

    public void ReturnObstaclesToPools(ProceduralTerrainManager s)
    {
        foreach (var p in activePillars) s.ReturnObstacle(p, s.PillarPool);
        foreach (var w in activeWalls) s.ReturnObstacle(w, s.WallPool);
        foreach (var f in activeFloors) s.ReturnObstacle(f, s.FloorPool);
        foreach (var l in activeLedges) s.ReturnObstacle(l, s.LedgePool);
        foreach (var r in activeRamps) s.ReturnObstacle(r, s.RampPool);
        
        activePillars.Clear();
        activeWalls.Clear();
        activeFloors.Clear();
        activeLedges.Clear();
        activeRamps.Clear();
    }

    private bool IsSpaceOccupied(Bounds proposedBounds)
    {
        foreach (Bounds b in occupiedSpaces) { if (b.Intersects(proposedBounds)) return true; }
        return false;
    }

    // --- DEPTH MODIFIER ACCESSORS ---
    public static float GetDepthMultiplier(float worldZ, ProceduralTerrainManager s) 
    { 
        return Mathf.Max(1f, 1f + (worldZ * s.depthGrowthRate)); 
    }

    public static float GetWidthMultiplier(float worldZ, ProceduralTerrainManager s)
    {
        float depthMult = GetDepthMultiplier(worldZ, s);
        return 1f + ((depthMult - 1f) * s.widthExpansionPercentage);
    }

    public static float GetHeightStretchMultiplier(float worldZ, ProceduralTerrainManager s)
    {
        float depthMult = GetDepthMultiplier(worldZ, s);
        return 1f + ((depthMult - 1f) * s.depthStretchPercentage);
    }

    public static float GetObstacleSizeMultiplier(float worldZ, ProceduralTerrainManager s)
    {
        float depthMult = GetDepthMultiplier(worldZ, s);
        return 1f + ((depthMult - 1f) * s.obstacleSizeGrowthPercentage);
    }

    public static void CalculateZones(float worldZ, ProceduralTerrainManager s, 
        out float z1, out float z2, out float z3, out float z4, out float z5, out float z6, out float z7,
        out float lh, out float mh, out float uh, out float dwh)
    {
        float nCenter = Mathf.PerlinNoise(s.seed + 100, worldZ * s.profileChangeSpeed);
        float nLowerH = Mathf.PerlinNoise(s.seed + 200, worldZ * s.profileChangeSpeed);
        float nLowerA = Mathf.PerlinNoise(s.seed + 300, worldZ * s.profileChangeSpeed);
        float nLowerLedgeW = Mathf.PerlinNoise(s.seed + 400, worldZ * s.profileChangeSpeed);
        float nMiddleH = Mathf.PerlinNoise(s.seed + 420, worldZ * s.profileChangeSpeed);
        float nMiddleA = Mathf.PerlinNoise(s.seed + 440, worldZ * s.profileChangeSpeed);
        float nUpperLedgeW = Mathf.PerlinNoise(s.seed + 460, worldZ * s.profileChangeSpeed);
        float nUpperH = Mathf.PerlinNoise(s.seed + 500, worldZ * s.profileChangeSpeed);
        float nUpperA = Mathf.PerlinNoise(s.seed + 600, worldZ * s.profileChangeSpeed);
        float nDepthA = Mathf.PerlinNoise(s.seed + 700, worldZ * s.profileChangeSpeed);
        float nDepthH = Mathf.PerlinNoise(s.seed + 800, worldZ * s.profileChangeSpeed);

        float depthMult = GetDepthMultiplier(worldZ, s);
        float widthMult = GetWidthMultiplier(worldZ, s);

        z1 = Mathf.Lerp(s.minCenterWidth, s.maxCenterWidth, nCenter) / 2f;
        lh = Mathf.Lerp(s.minLowerWallHeight, s.maxLowerWallHeight, nLowerH);
        mh = Mathf.Lerp(s.minMiddleWallHeight, s.maxMiddleWallHeight, nMiddleH);
        uh = Mathf.Lerp(s.minUpperWallHeight, s.maxUpperWallHeight, nUpperH);

        float baseDwh = Mathf.Lerp(s.minDepthWallBaseHeight, s.maxDepthWallBaseHeight, nDepthH);
        float extraDepth = (lh + mh + uh + baseDwh) * (depthMult - 1f) * s.depthStretchPercentage;
        dwh = baseDwh + extraDepth;

        float lowerAngle = Mathf.Clamp(Mathf.Lerp(s.minLowerWallAngle, s.maxLowerWallAngle, nLowerA), 1f, 89.9f);
        float middleAngle = Mathf.Clamp(Mathf.Lerp(s.minMiddleWallAngle, s.maxMiddleWallAngle, nMiddleA), 1f, 89.9f);
        float upperAngle = Mathf.Clamp(Mathf.Lerp(s.minUpperWallAngle, s.maxUpperWallAngle, nUpperA), 1f, 89.9f);
        float depthAngle = Mathf.Clamp(Mathf.Lerp(s.minDepthWallAngle, s.maxDepthWallAngle, nDepthA), 1f, 89.9f);

        float lowerWidth = (lh / Mathf.Tan(lowerAngle * Mathf.Deg2Rad));
        float middleWidth = (mh / Mathf.Tan(middleAngle * Mathf.Deg2Rad));
        float upperWidth = (uh / Mathf.Tan(upperAngle * Mathf.Deg2Rad));
        
        float depthWallWidth = (dwh / Mathf.Tan(depthAngle * Mathf.Deg2Rad)) * widthMult;
        float lowerLedgeWidth = Mathf.Lerp(s.minLowerLedgeWidth, s.maxLowerLedgeWidth, nLowerLedgeW) * widthMult;
        float upperLedgeWidth = Mathf.Lerp(s.minUpperLedgeWidth, s.maxUpperLedgeWidth, nUpperLedgeW) * widthMult;
        
        z2 = z1 + lowerWidth;
        z3 = z2 + lowerLedgeWidth;
        z4 = z3 + middleWidth;
        z5 = z4 + upperLedgeWidth;
        z6 = z5 + upperWidth;
        z7 = z6 + depthWallWidth;
    }

    private static float GetWarpedLocalX(float t, float z1, float z2, float z3, float z4, float z5, float z6, float z7, float rowHalfWidth)
    {
        if (t <= 0.03f) return Mathf.Lerp(-rowHalfWidth, -z7, t / 0.03f); 
        if (t <= 0.10f) return Mathf.Lerp(-z7, -z6, (t - 0.03f) / 0.07f); 
        if (t <= 0.18f) return Mathf.Lerp(-z6, -z5, (t - 0.10f) / 0.08f); 
        if (t <= 0.22f) return Mathf.Lerp(-z5, -z4, (t - 0.18f) / 0.04f); 
        if (t <= 0.30f) return Mathf.Lerp(-z4, -z3, (t - 0.22f) / 0.08f); 
        if (t <= 0.34f) return Mathf.Lerp(-z3, -z2, (t - 0.30f) / 0.04f); 
        if (t <= 0.42f) return Mathf.Lerp(-z2, -z1, (t - 0.34f) / 0.08f); 
        if (t <= 0.50f) return Mathf.Lerp(-z1, 0f, (t - 0.42f) / 0.08f); 
        
        if (t <= 0.58f) return Mathf.Lerp(0f, z1, (t - 0.50f) / 0.08f); 
        if (t <= 0.66f) return Mathf.Lerp(z1, z2, (t - 0.58f) / 0.08f); 
        if (t <= 0.70f) return Mathf.Lerp(z2, z3, (t - 0.66f) / 0.04f); 
        if (t <= 0.78f) return Mathf.Lerp(z3, z4, (t - 0.70f) / 0.08f); 
        if (t <= 0.82f) return Mathf.Lerp(z4, z5, (t - 0.78f) / 0.04f); 
        if (t <= 0.90f) return Mathf.Lerp(z5, z6, (t - 0.82f) / 0.08f); 
        if (t <= 0.97f) return Mathf.Lerp(z6, z7, (t - 0.90f) / 0.07f); 
        return Mathf.Lerp(z7, rowHalfWidth, (t - 0.97f) / 0.03f);       
    }

    private static float GetHeightForX(float baseLocalX, float worldX, float worldZ, float z1, float z2, float z3, float z4, float z5, float z6, float z7, float lh, float mh, float uh, float dwh, ProceduralTerrainManager s)
    {
        float xDist = Mathf.Abs(baseLocalX);
        float baseY = 0f;
        float wallRoughness = 0f;
        float rawNoise = Mathf.PerlinNoise(worldX * s.wallNoiseFrequency, worldZ * s.wallNoiseFrequency) * s.wallNoiseStrength;
        float eps = 0.001f;

        if (xDist <= z1 + eps) baseY = 0f;
        else if (xDist <= z2 + eps) { float w = z2 - z1; float p = w > 0.001f ? (xDist - z1) / w : 1f; baseY = p * lh; wallRoughness = rawNoise * Mathf.Min(Mathf.Clamp01(p * 10f), Mathf.Clamp01((1f - p) * 10f)); }
        else if (xDist <= z3 + eps) { baseY = lh; wallRoughness = 0f; }
        else if (xDist <= z4 + eps) { float w = z4 - z3; float p = w > 0.001f ? (xDist - z3) / w : 1f; baseY = lh + (p * mh); wallRoughness = rawNoise * Mathf.Min(Mathf.Clamp01(p * 10f), Mathf.Clamp01((1f - p) * 10f)); }
        else if (xDist <= z5 + eps) { baseY = lh + mh; wallRoughness = 0f; }
        else if (xDist <= z6 + eps) { float w = z6 - z5; float p = w > 0.001f ? (xDist - z5) / w : 1f; baseY = lh + mh + (p * uh); wallRoughness = rawNoise * Mathf.Min(Mathf.Clamp01(p * 10f), Mathf.Clamp01((1f - p) * 10f)); }
        else if (xDist <= z7 + eps) { float w = z7 - z6; float p = w > 0.001f ? (xDist - z6) / w : 1f; baseY = lh + mh + uh + (p * dwh); wallRoughness = rawNoise * Mathf.Min(Mathf.Clamp01(p * 10f), Mathf.Clamp01((1f - p) * 10f)); }
        else { baseY = lh + mh + uh + dwh; wallRoughness = rawNoise * Mathf.Clamp01((xDist - z7) / 5f); }

        return baseY + wallRoughness;
    }

    public static float GetFloorY(float worldZ, ProceduralTerrainManager s)
    {
        float floorY = worldZ * s.globalTiltBias;
        float heightChangeSpeed = s.profileChangeSpeed * 0.5f;

        float dynamicMacroHeight = Mathf.Lerp(s.minMacroHillHeight, s.maxMacroHillHeight, Mathf.PerlinNoise(s.seed + 1000f, worldZ * heightChangeSpeed));
        float dynamicHillHeight = Mathf.Lerp(s.minHillHeight, s.maxHillHeight, Mathf.PerlinNoise(s.seed + 2000f, worldZ * heightChangeSpeed));
        float dynamicBumpStrength = Mathf.Lerp(s.minMicroBumpStrength, s.maxMicroBumpStrength, Mathf.PerlinNoise(s.seed + 3000f, worldZ * heightChangeSpeed));

        floorY += (Mathf.PerlinNoise(s.seed + 10f, worldZ * s.macroHillFrequency) - 0.5f) * dynamicMacroHeight;
        floorY += (Mathf.PerlinNoise(s.seed, worldZ * s.hillFrequency) - 0.5f) * dynamicHillHeight;
        floorY += (Mathf.PerlinNoise(s.seed + 50f, worldZ * s.microBumpFrequency) - 0.5f) * dynamicBumpStrength;
        
        return floorY;
    }

    public static float GetBendOffset(float worldZ, ProceduralTerrainManager s) { return (Mathf.PerlinNoise(s.seed, worldZ * s.bendFrequency) - 0.5f) * s.bendAmplitude; }

    public static Vector3 GetRavineDirection(float worldZ, ProceduralTerrainManager s)
    {
        float delta = 2f;
        float dx = GetBendOffset(worldZ + delta, s) - GetBendOffset(worldZ - delta, s);
        float dy = GetFloorY(worldZ + delta, s) - GetFloorY(worldZ - delta, s);
        return new Vector3(dx, dy, delta * 2f).normalized;
    }

    public static float GetWallDistanceAtHeight(float heightOffset, float worldZ, ProceduralTerrainManager s)
    {
        CalculateZones(worldZ, s, out float z1, out float z2, out float z3, out float z4, out float z5, out float z6, out float z7, out float lh, out float mh, out float uh, out float dwh);

        if (heightOffset <= 0f) return z1;
        if (heightOffset <= lh) return z1 + (heightOffset / Mathf.Max(lh, 0.001f)) * (z2 - z1);
        if (heightOffset <= lh + 0.5f) return z2 + 0.5f * (z3 - z2);
        if (heightOffset <= lh + mh) return z3 + ((heightOffset - lh) / Mathf.Max(mh, 0.001f)) * (z4 - z3);
        if (heightOffset <= lh + mh + 0.5f) return z4 + 0.5f * (z5 - z4);
        if (heightOffset <= lh + mh + uh) return z5 + ((heightOffset - lh - mh) / Mathf.Max(uh, 0.001f)) * (z6 - z5);
        if (heightOffset <= lh + mh + uh + dwh) return z6 + ((heightOffset - lh - mh - uh) / Mathf.Max(dwh, 0.001f)) * (z7 - z6);
        
        return z7;
    }

    // --- EXACT MATHEMATICAL TERRAIN HEIGHT AT ANY WORLD (X, Z) ---
    public static float GetExactTerrainHeight(float worldX, float worldZ, ProceduralTerrainManager s)
    {
        float bendOffset = GetBendOffset(worldZ, s);
        float baseLocalX = worldX - bendOffset;
        float floorY = GetFloorY(worldZ, s);

        CalculateZones(worldZ, s, out float z1, out float z2, out float z3, out float z4, out float z5, out float z6, out float z7,
            out float lh, out float mh, out float uh, out float dwh);

        float wallProfileHeight = GetHeightForX(baseLocalX, worldX, worldZ, z1, z2, z3, z4, z5, z6, z7, lh, mh, uh, dwh, s);
        return floorY + wallProfileHeight;
    }

    private static float SnapSizeToGrid(float val, float grid) { return grid <= 0.001f ? val : Mathf.Max(grid, Mathf.Round(val / grid) * grid); }
    private static float SnapPositionToGrid(float pos, float size, float gridSize)
    {
        if (gridSize <= 0.001f) return pos;
        int gridCells = Mathf.RoundToInt(size / gridSize);
        if (gridCells % 2 != 0) 
        {
            float halfGrid = gridSize * 0.5f;
            return Mathf.Round((pos - halfGrid) / gridSize) * gridSize + halfGrid;
        }
        return Mathf.Round(pos / gridSize) * gridSize;
    }

    private static void GetPathInfo(int pathIdx, float worldZ, ProceduralTerrainManager s, 
        out float pathCenterX, out float pathWidth, out float baseHeightOffset, out bool isValid)
    {
        CalculateZones(worldZ, s, out float z1, out float z2, out float z3, out float z4, out float z5, out _, out _, out float lh, out float mh, out _, out _);

        switch (pathIdx)
        {
            case 0: // Center Floor
                pathCenterX = 0f;
                pathWidth = z1 * 2f;
                baseHeightOffset = 0f;
                isValid = pathWidth >= 3f;
                break;
            case 1: // Lower Left Ledge
                pathWidth = z3 - z2;
                pathCenterX = -(z2 + z3) * 0.5f;
                baseHeightOffset = lh;
                isValid = pathWidth >= 1.5f;
                break;
            case 2: // Lower Right Ledge
                pathWidth = z3 - z2;
                pathCenterX = (z2 + z3) * 0.5f;
                baseHeightOffset = lh;
                isValid = pathWidth >= 1.5f;
                break;
            case 3: // Upper Left Ledge
                pathWidth = z5 - z4;
                pathCenterX = -(z4 + z5) * 0.5f;
                baseHeightOffset = lh + mh;
                isValid = pathWidth >= 1.5f;
                break;
            case 4: // Upper Right Ledge
                pathWidth = z5 - z4;
                pathCenterX = (z4 + z5) * 0.5f;
                baseHeightOffset = lh + mh;
                isValid = pathWidth >= 1.5f;
                break;
            default:
                pathCenterX = 0f;
                pathWidth = 0f;
                baseHeightOffset = 0f;
                isValid = false;
                break;
        }
    }

    public static void GetPathRampXBounds(int pathIdx, float worldZ, float width, ProceduralTerrainManager s,
        out float xLeft, out float xRight)
    {
        CalculateZones(worldZ, s, out float z1, out float z2, out float z3, out float z4, out float z5, out _, out _, out _, out _, out _, out _);
        float bend = GetBendOffset(worldZ, s);

        switch (pathIdx)
        {
            case 0: // Center Floor
                xLeft = bend - (width * 0.5f);
                xRight = bend + (width * 0.5f);
                break;

            case 1: // Lower Left Ledge
            {
                float pathCenterX = -(z2 + z3) * 0.5f;
                float xRightLocal = Mathf.Min(pathCenterX + (width * 0.5f), -z2);
                float xLeftLocal = xRightLocal - width;
                xLeft = bend + xLeftLocal;
                xRight = bend + xRightLocal;
                break;
            }

            case 2: // Lower Right Ledge
            {
                float pathCenterX = (z2 + z3) * 0.5f;
                float xLeftLocal = Mathf.Max(pathCenterX - (width * 0.5f), z2);
                float xRightLocal = xLeftLocal + width;
                xLeft = bend + xLeftLocal;
                xRight = bend + xRightLocal;
                break;
            }

            case 3: // Upper Left Ledge
            {
                float pathCenterX = -(z4 + z5) * 0.5f;
                float xRightLocal = Mathf.Min(pathCenterX + (width * 0.5f), -z4);
                float xLeftLocal = xRightLocal - width;
                xLeft = bend + xLeftLocal;
                xRight = bend + xRightLocal;
                break;
            }

            case 4: // Upper Right Ledge
            {
                float pathCenterX = (z4 + z5) * 0.5f;
                float xLeftLocal = Mathf.Max(pathCenterX - (width * 0.5f), z4);
                float xRightLocal = xLeftLocal + width;
                xLeft = bend + xLeftLocal;
                xRight = bend + xRightLocal;
                break;
            }

            default:
                xLeft = bend - (width * 0.5f);
                xRight = bend + (width * 0.5f);
                break;
        }
    }

    // --- SEAMLESS CONTINUOUS SINGLE-MESH RAMP GENERATION ---
    public void GenerateRamps(ProceduralTerrainManager s, float startZ)
    {
        if (s.nextPathRampZ == null || s.nextPathRampZ.Length != 5)
        {
            s.nextPathRampZ = new float[5];
            for (int i = 0; i < 5; i++) s.nextPathRampZ[i] = startZ;
        }

        for (int pathIdx = 0; pathIdx < 5; pathIdx++)
        {
            GenerateRampsForPath(s, startZ, pathIdx);
        }
    }

    private void GenerateRampsForPath(ProceduralTerrainManager s, float startZ, int pathIdx)
    {
        if (s.nextPathRampZ[pathIdx] < startZ) 
            s.nextPathRampZ[pathIdx] = startZ + Random.Range(0f, s.minRampSpacing);

        while (s.nextPathRampZ[pathIdx] < startZ + s.chunkLength)
        {
            float zStart = s.nextPathRampZ[pathIdx];
            GetPathInfo(pathIdx, zStart, s, out _, out float pathWidth_start, out _, out bool validStart);

            if (!validStart)
            {
                s.nextPathRampZ[pathIdx] += 6f;
                continue;
            }

            float depthMult = GetDepthMultiplier(zStart, s);
            float finalChance = Mathf.Clamp01(s.rampSpawnChance + ((depthMult - 1f) * s.obstacleSpawnChanceGrowth));
            
            if (Random.value > finalChance)
            {
                s.nextPathRampZ[pathIdx] += Random.Range(s.minRampSpacing, s.maxRampSpacing);
                continue;
            }

            // Respect both Width Expansion and Vertical Depth Stretch modifiers
            float widthMult = GetWidthMultiplier(zStart, s);
            float heightMult = GetHeightStretchMultiplier(zStart, s);
            float sizeMult = GetObstacleSizeMultiplier(zStart, s);
            
            float targetWidth = Random.Range(s.minRampWidth, s.maxRampWidth) * widthMult * sizeMult;
            float rise = Random.Range(s.minRampRise, s.maxRampRise) * heightMult * sizeMult;
            float upRun = Random.Range(s.minRampSlantLength, s.maxRampSlantLength) * heightMult * sizeMult;
            float downRun = Random.Range(s.minRampSlantLength, s.maxRampSlantLength) * heightMult * sizeMult;
            float platformLength = Random.Range(s.minRampPlatformLength, s.maxRampPlatformLength) * sizeMult;
            float embedDepth = s.rampGroundEmbedDepth * heightMult;

            if (s.alignToGrid)
            {
                targetWidth = SnapSizeToGrid(targetWidth, s.gridSize);
                upRun = SnapSizeToGrid(upRun, s.gridSize);
                platformLength = SnapSizeToGrid(platformLength, s.gridSize);
                downRun = SnapSizeToGrid(downRun, s.gridSize);
                rise = SnapSizeToGrid(rise, s.gridSize);
            }

            float totalLength = upRun + platformLength + downRun;
            float zEnd = zStart + totalLength;
            float zMid = zStart + (totalLength * 0.5f);

            GetPathInfo(pathIdx, zMid, s, out _, out float pathWidth_mid, out _, out bool validMid);
            GetPathInfo(pathIdx, zEnd, s, out _, out float pathWidth_end, out _, out bool validEnd);

            if (!validMid || !validEnd)
            {
                s.nextPathRampZ[pathIdx] += 6f;
                continue;
            }

            float minPathWidth = Mathf.Min(pathWidth_start, Mathf.Min(pathWidth_mid, pathWidth_end));
            if (minPathWidth < 1.5f)
            {
                s.nextPathRampZ[pathIdx] += 6f;
                continue;
            }

            float width = Mathf.Max(3f, targetWidth);
            if (s.alignToGrid) width = SnapSizeToGrid(width, s.gridSize);

            GetPathRampXBounds(pathIdx, zMid, width, s, out float midXLeft, out float midXRight);
            float midCenterX = (midXLeft + midXRight) * 0.5f;
            GetPathInfo(pathIdx, zMid, s, out _, out _, out float baseHeightOffset_mid, out _);
            float midGroundY = GetFloorY(zMid, s) + baseHeightOffset_mid;

            Bounds rampBounds = new Bounds(new Vector3(midCenterX, midGroundY + (rise * 0.5f), zMid), 
                                          new Vector3(width + 1f, rise + embedDepth + 2f, totalLength));
            rampBounds.Expand(-0.1f);

            if (IsSpaceOccupied(rampBounds))
            {
                s.nextPathRampZ[pathIdx] += s.alignToGrid ? s.gridSize : 5f;
                continue;
            }

            occupiedSpaces.Add(rampBounds);

            BuildSeamlessRampMesh(s, zStart, pathIdx, width, upRun, platformLength, downRun, rise, embedDepth);

            s.nextPathRampZ[pathIdx] += totalLength + Random.Range(s.minRampSpacing, s.maxRampSpacing);
        }
    }

    private void BuildSeamlessRampMesh(ProceduralTerrainManager s, float zStart, int pathIdx, 
        float width, float upRun, float platformLength, float downRun, float rise, float embedDepth)
    {
        float totalLength = upRun + platformLength + downRun;
        float zEnd = zStart + totalLength;

        GetPathInfo(pathIdx, zStart, s, out _, out _, out float baseHeightOffset_start, out _);
        GetPathInfo(pathIdx, zEnd, s, out _, out _, out float baseHeightOffset_end, out _);

        float groundY_start = GetFloorY(zStart, s) + baseHeightOffset_start;
        float groundY_end = GetFloorY(zEnd, s) + baseHeightOffset_end;
        float topPlatformY = groundY_start + rise;

        int segmentsUp = 3;
        int segmentsFlat = 2;
        int segmentsDown = 3;
        int totalSections = segmentsUp + segmentsFlat + segmentsDown + 1;

        List<float> localZOffsets = new List<float>(totalSections);
        List<float> topSurfaceHeights = new List<float>(totalSections);

        for (int i = 0; i <= segmentsUp; i++)
        {
            float t = (float)i / segmentsUp;
            float z = t * upRun;
            localZOffsets.Add(z);
            float y = Mathf.Lerp(groundY_start - 0.15f, topPlatformY, t);
            topSurfaceHeights.Add(y);
        }

        for (int i = 1; i <= segmentsFlat; i++)
        {
            float t = (float)i / segmentsFlat;
            float z = upRun + (t * platformLength);
            localZOffsets.Add(z);
            topSurfaceHeights.Add(topPlatformY);
        }

        for (int i = 1; i <= segmentsDown; i++)
        {
            float t = (float)i / segmentsDown;
            float z = upRun + platformLength + (t * downRun);
            localZOffsets.Add(z);
            float y = Mathf.Lerp(topPlatformY, groundY_end - 0.15f, t);
            topSurfaceHeights.Add(y);
        }

        int K = localZOffsets.Count;
        Vector3[] tl = new Vector3[K];
        Vector3[] tr = new Vector3[K];
        Vector3[] bl = new Vector3[K];
        Vector3[] br = new Vector3[K];

        for (int i = 0; i < K; i++)
        {
            float worldZ = zStart + localZOffsets[i];
            float localChunkZ = worldZ - transform.position.z;

            GetPathRampXBounds(pathIdx, worldZ, width, s, out float xLeft, out float xRight);

            float terrainY_L = GetExactTerrainHeight(xLeft, worldZ, s);
            float terrainY_R = GetExactTerrainHeight(xRight, worldZ, s);

            float topY = topSurfaceHeights[i];

            float bottomY_L = Mathf.Min(terrainY_L, topY) - embedDepth;
            float bottomY_R = Mathf.Min(terrainY_R, topY) - embedDepth;

            tl[i] = new Vector3(xLeft, topY, localChunkZ);
            tr[i] = new Vector3(xRight, topY, localChunkZ);
            bl[i] = new Vector3(xLeft, bottomY_L, localChunkZ);
            br[i] = new Vector3(xRight, bottomY_R, localChunkZ);
        }

        List<Vector3> verts = new List<Vector3>();
        List<Vector2> uvsList = new List<Vector2>();
        List<int> tris = new List<int>();

        float tile = s.obstacleMaterialTiling;

        int topStartIdx = verts.Count;
        for (int i = 0; i < K; i++)
        {
            verts.Add(tl[i]);
            verts.Add(tr[i]);
            uvsList.Add(new Vector2(0f, localZOffsets[i] * tile));
            uvsList.Add(new Vector2(width * tile, localZOffsets[i] * tile));
        }
        for (int i = 0; i < K - 1; i++)
        {
            int v = topStartIdx + (i * 2);
            tris.Add(v + 0); tris.Add(v + 2); tris.Add(v + 1);
            tris.Add(v + 1); tris.Add(v + 2); tris.Add(v + 3);
        }

        int leftStartIdx = verts.Count;
        for (int i = 0; i < K; i++)
        {
            verts.Add(bl[i]);
            verts.Add(tl[i]);
            uvsList.Add(new Vector2(localZOffsets[i] * tile, bl[i].y * tile));
            uvsList.Add(new Vector2(localZOffsets[i] * tile, tl[i].y * tile));
        }
        for (int i = 0; i < K - 1; i++)
        {
            int v = leftStartIdx + (i * 2);
            tris.Add(v + 0); tris.Add(v + 2); tris.Add(v + 1);
            tris.Add(v + 1); tris.Add(v + 2); tris.Add(v + 3);
        }

        int rightStartIdx = verts.Count;
        for (int i = 0; i < K; i++)
        {
            verts.Add(tr[i]);
            verts.Add(br[i]);
            uvsList.Add(new Vector2(localZOffsets[i] * tile, tr[i].y * tile));
            uvsList.Add(new Vector2(localZOffsets[i] * tile, br[i].y * tile));
        }
        for (int i = 0; i < K - 1; i++)
        {
            int v = rightStartIdx + (i * 2);
            tris.Add(v + 0); tris.Add(v + 2); tris.Add(v + 1);
            tris.Add(v + 1); tris.Add(v + 2); tris.Add(v + 3);
        }

        int fCap = verts.Count;
        verts.Add(bl[0]); verts.Add(br[0]); verts.Add(tr[0]); verts.Add(tl[0]);
        uvsList.Add(new Vector2(0, 0)); uvsList.Add(new Vector2(width * tile, 0));
        uvsList.Add(new Vector2(width * tile, (tl[0].y - bl[0].y) * tile)); uvsList.Add(new Vector2(0, (tl[0].y - bl[0].y) * tile));
        tris.Add(fCap + 0); tris.Add(fCap + 2); tris.Add(fCap + 1);
        tris.Add(fCap + 0); tris.Add(fCap + 3); tris.Add(fCap + 2);

        int bCap = verts.Count;
        verts.Add(br[K - 1]); verts.Add(bl[K - 1]); verts.Add(tl[K - 1]); verts.Add(tr[K - 1]);
        uvsList.Add(new Vector2(0, 0)); uvsList.Add(new Vector2(width * tile, 0));
        uvsList.Add(new Vector2(width * tile, (tr[K - 1].y - br[K - 1].y) * tile)); uvsList.Add(new Vector2(0, (tr[K - 1].y - br[K - 1].y) * tile));
        tris.Add(bCap + 0); tris.Add(bCap + 2); tris.Add(bCap + 1);
        tris.Add(bCap + 0); tris.Add(bCap + 3); tris.Add(bCap + 2);

        int botStartIdx = verts.Count;
        for (int i = 0; i < K; i++)
        {
            verts.Add(br[i]);
            verts.Add(bl[i]);
            uvsList.Add(new Vector2(0f, localZOffsets[i] * tile));
            uvsList.Add(new Vector2(width * tile, localZOffsets[i] * tile));
        }
        for (int i = 0; i < K - 1; i++)
        {
            int v = botStartIdx + (i * 2);
            tris.Add(v + 0); tris.Add(v + 2); tris.Add(v + 1);
            tris.Add(v + 1); tris.Add(v + 2); tris.Add(v + 3);
        }

        GameObject rampObj = s.GetRampObstacle(s.rampMaterial != null ? s.rampMaterial : s.terrainMaterial);
        rampObj.transform.SetParent(this.transform);
        rampObj.transform.localPosition = Vector3.zero;
        rampObj.transform.localRotation = Quaternion.identity;
        rampObj.transform.localScale = Vector3.one;

        MeshFilter mf = rampObj.GetComponent<MeshFilter>();
        Mesh mesh = mf.sharedMesh;
        if (mesh == null) { mesh = new Mesh(); mesh.MarkDynamic(); mf.sharedMesh = mesh; }

        mesh.Clear();
        mesh.SetVertices(verts);
        mesh.SetUVs(0, uvsList);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();

        MeshCollider mc = rampObj.GetComponent<MeshCollider>();
        mc.sharedMesh = null;
        mc.sharedMesh = mesh;

        activeRamps.Add(rampObj);
    }

    // --- DENSE FLOOD GENERATION LOGIC ---

    public void GeneratePillars(ProceduralTerrainManager s, float startZ)
    {
        float midZ = startZ + (s.chunkLength * 0.5f);
        float depthMult = GetDepthMultiplier(midZ, s);
        float finalChance = Mathf.Clamp01(s.pillarSpawnChance + ((depthMult - 1f) * s.obstacleSpawnChanceGrowth));
        if (finalChance <= 0.001f) return;

        float heightMult = GetHeightStretchMultiplier(midZ, s);
        float sizeMult = GetObstacleSizeMultiplier(midZ, s);

        float minH = Mathf.Min(s.minPillarSpawnHeight, s.maxPillarSpawnHeight) * heightMult;
        float maxH = Mathf.Max(s.minPillarSpawnHeight, s.maxPillarSpawnHeight) * heightMult;

        float stepZ = s.alignToGrid ? s.gridSize : Mathf.Max(1f, s.minPillarLength * sizeMult * 0.5f);
        float stepY = s.alignToGrid ? s.gridSize : Mathf.Max(1f, s.minPillarHeight * heightMult * sizeMult * 0.5f);

        for (float z = 0; z < s.chunkLength; z += stepZ)
        {
            for (float y = minH; y <= maxH; y += stepY)
            {
                if (Random.value > finalChance) continue;
                
                SpawnSurfaceObstacle(s, s.PillarPool, s.pillarMaterial, startZ, z, y, -1f,
                    s.minPillarWidth, s.maxPillarWidth, s.minPillarHeight, s.maxPillarHeight, s.minPillarLength, s.maxPillarLength, s.pillarEmbedRatio, activePillars);

                SpawnSurfaceObstacle(s, s.PillarPool, s.pillarMaterial, startZ, z, y, 1f,
                    s.minPillarWidth, s.maxPillarWidth, s.minPillarHeight, s.maxPillarHeight, s.minPillarLength, s.maxPillarLength, s.pillarEmbedRatio, activePillars);
            }
        }
    }

    // --- GROUPED WALLS & FLOORS GENERATION ---

    public void GenerateWalls(ProceduralTerrainManager s, float startZ)
    {
        SpawnGroupedObstacles(s, startZ, s.WallPool, s.wallMaterial, activeWalls,
            s.wallSpawnChance, s.minWallWidth, s.maxWallWidth, s.minWallHeight, s.maxWallHeight,
            s.minWallLength, s.maxWallLength, s.minWallSpawnHeight, s.maxWallSpawnHeight,
            s.wallEmbedRatio, s.minWallBunchSize, s.maxWallBunchSize);
    }

    public void GenerateFloors(ProceduralTerrainManager s, float startZ)
    {
        SpawnGroupedObstacles(s, startZ, s.FloorPool, s.floorMaterial, activeFloors,
            s.floorSpawnChance, s.minFloorWidth, s.maxFloorWidth, s.minFloorHeight, s.maxFloorHeight,
            s.minFloorLength, s.maxFloorLength, s.minFloorSpawnHeight, s.maxFloorSpawnHeight,
            s.floorEmbedRatio, s.minFloorBunchSize, s.maxFloorBunchSize);
    }

    private void SpawnGroupedObstacles(ProceduralTerrainManager s, float startZ, Queue<GameObject> pool, Material customMat, 
        List<GameObject> activeTracker, float spawnChance, float minW, float maxW, float minH, float maxH, 
        float minL, float maxL, float minSpawnH, float maxSpawnH, float embedRatio, int minBunchSize, int maxBunchSize)
    {
        float midZ = startZ + (s.chunkLength * 0.5f);
        float depthMult = GetDepthMultiplier(midZ, s);
        float finalChance = Mathf.Clamp01(spawnChance + ((depthMult - 1f) * s.obstacleSpawnChanceGrowth));
        if (finalChance <= 0.001f) return;

        float heightMult = GetHeightStretchMultiplier(midZ, s);
        float sizeMult = GetObstacleSizeMultiplier(midZ, s);

        float actualMinH = Mathf.Min(minSpawnH, maxSpawnH) * heightMult;
        float actualMaxH = Mathf.Max(minSpawnH, maxSpawnH) * heightMult;

        float stepZ = s.alignToGrid ? s.gridSize : Mathf.Max(2f, minL * sizeMult * 0.75f);
        float stepY = s.alignToGrid ? s.gridSize : Mathf.Max(2f, minH * heightMult * sizeMult * 0.75f);

        int numZ = Mathf.Max(1, Mathf.FloorToInt(s.chunkLength / stepZ));
        int numY = Mathf.Max(1, Mathf.FloorToInt((actualMaxH - actualMinH) / stepY));
        int totalCells = numZ * numY;
        
        int targetSpawns = Mathf.Max(1, Mathf.RoundToInt(totalCells * finalChance));

        float[] sides = new float[] { -1f, 1f };
        Vector2Int[] neighborOffsets = new Vector2Int[]
        {
            new Vector2Int(1, 0), new Vector2Int(-1, 0),
            new Vector2Int(0, 1), new Vector2Int(0, -1),
            new Vector2Int(1, 1), new Vector2Int(1, -1),
            new Vector2Int(-1, 1), new Vector2Int(-1, -1)
        };

        foreach (float side in sides)
        {
            bool[,] visited = new bool[numZ, numY];
            int spawnedCount = 0;
            int maxAttempts = totalCells * 3;
            int attempts = 0;

            while (spawnedCount < targetSpawns && attempts < maxAttempts)
            {
                attempts++;

                List<Vector2Int> availableSeeds = new List<Vector2Int>();
                for (int zIdx = 0; zIdx < numZ; zIdx++)
                {
                    for (int yIdx = 0; yIdx < numY; yIdx++)
                    {
                        if (!visited[zIdx, yIdx]) availableSeeds.Add(new Vector2Int(zIdx, yIdx));
                    }
                }

                if (availableSeeds.Count == 0) break;

                Vector2Int seed = availableSeeds[Random.Range(0, availableSeeds.Count)];
                visited[seed.x, seed.y] = true;

                int bunchTarget = Random.Range(Mathf.Min(minBunchSize, maxBunchSize), Mathf.Max(minBunchSize, maxBunchSize) + 1);
                bunchTarget = Mathf.Min(bunchTarget, targetSpawns - spawnedCount);

                List<Vector2Int> currentBunch = new List<Vector2Int> { seed };
                List<Vector2Int> frontier = new List<Vector2Int>();

                void AddUnvisitedNeighbors(Vector2Int cell)
                {
                    for (int o = 0; o < neighborOffsets.Length; o++)
                    {
                        int nx = cell.x + neighborOffsets[o].x;
                        int ny = cell.y + neighborOffsets[o].y;
                        if (nx >= 0 && nx < numZ && ny >= 0 && ny < numY && !visited[nx, ny])
                        {
                            Vector2Int neighbor = new Vector2Int(nx, ny);
                            if (!frontier.Contains(neighbor)) frontier.Add(neighbor);
                        }
                    }
                }

                AddUnvisitedNeighbors(seed);

                while (currentBunch.Count < bunchTarget && frontier.Count > 0)
                {
                    int pickIdx = Random.Range(0, frontier.Count);
                    Vector2Int picked = frontier[pickIdx];
                    frontier.RemoveAt(pickIdx);

                    if (!visited[picked.x, picked.y])
                    {
                        visited[picked.x, picked.y] = true;
                        currentBunch.Add(picked);
                        AddUnvisitedNeighbors(picked);
                    }
                }

                for (int i = 0; i < currentBunch.Count; i++)
                {
                    Vector2Int cell = currentBunch[i];
                    float localZ = cell.x * stepZ;
                    float heightOffset = actualMinH + (cell.y * stepY);

                    if (SpawnSurfaceObstacle(s, pool, customMat, startZ, localZ, heightOffset, side,
                        minW, maxW, minH, maxH, minL, maxL, embedRatio, activeTracker))
                    {
                        spawnedCount++;
                        if (spawnedCount >= targetSpawns) break;
                    }
                }
            }
        }
    }

    private bool SpawnSurfaceObstacle(ProceduralTerrainManager s, Queue<GameObject> pool, Material customMat, 
        float startZ, float localZ, float heightOffset, float side, 
        float minW, float maxW, float minH, float maxH, float minL, float maxL, float embedRatio, List<GameObject> activeTracker)
    {
        float worldZ = startZ + localZ;

        // Apply width expansion and vertical depth stretch modifiers
        float widthMult = GetWidthMultiplier(worldZ, s);
        float heightMult = GetHeightStretchMultiplier(worldZ, s);
        float sizeMult = GetObstacleSizeMultiplier(worldZ, s);
        
        float width = Random.Range(minW, maxW) * widthMult * sizeMult;
        float height = Random.Range(minH, maxH) * heightMult * sizeMult;
        float length = Random.Range(minL, maxL) * sizeMult;
        
        if (s.alignToGrid) { width = SnapSizeToGrid(width, s.gridSize); height = SnapSizeToGrid(height, s.gridSize); length = SnapSizeToGrid(length, s.gridSize); }

        float wallXDist = GetWallDistanceAtHeight(heightOffset, worldZ, s);
        float depthOffset = (0.5f - Mathf.Clamp01(embedRatio)) * width;

        Vector3 ravineCenterLocal = new Vector3(GetBendOffset(worldZ, s), GetFloorY(worldZ, s), localZ);
        Quaternion rotation = Quaternion.LookRotation(GetRavineDirection(worldZ, s), Vector3.up);
        Vector3 localPos = ravineCenterLocal + (rotation * Vector3.up * heightOffset) + (rotation * Vector3.right * (side * (wallXDist + depthOffset)));
        Vector3 globalPos = transform.position + localPos;

        if (s.alignToGrid)
        {
            globalPos.x = SnapPositionToGrid(globalPos.x, width, s.gridSize);
            globalPos.y = SnapPositionToGrid(globalPos.y, height, s.gridSize);
            globalPos.z = SnapPositionToGrid(globalPos.z, length, s.gridSize);
            localPos = globalPos - transform.position;
            rotation = Quaternion.identity;
        }

        Bounds proposedBounds = new Bounds(globalPos, new Vector3(width, height, length));
        proposedBounds.Expand(-0.1f); 
        if (IsSpaceOccupied(proposedBounds)) return false; 
        
        occupiedSpaces.Add(proposedBounds);

        GameObject obj = s.GetObstacle(pool, customMat != null ? customMat : s.terrainMaterial);
        obj.transform.SetParent(this.transform);
        activeTracker.Add(obj);

        obj.transform.localScale = new Vector3(width, height, length);
        UpdateCubeUVs(obj, s.baseCubeUVs, s.baseCubeNormals, s.obstacleMaterialTiling); 
        
        if (s.alignToGrid) { obj.transform.position = globalPos; obj.transform.rotation = rotation; }
        else { obj.transform.localPosition = localPos; obj.transform.localRotation = rotation; }

        return true;
    }

    public void GenerateLedges(ProceduralTerrainManager s, float startZ)
    {
        while (s.nextLeftLedgeZ < startZ + s.chunkLength)
        {
            float finalChance = Mathf.Clamp01(s.ledgeSpawnChance + ((GetDepthMultiplier(s.nextLeftLedgeZ, s) - 1f) * s.obstacleSpawnChanceGrowth));
            if (finalChance <= 0.001f) { s.nextLeftLedgeZ = startZ + s.chunkLength + 1f; break; }
            s.nextLeftLedgeZ += SpawnSingleLedge(s, startZ, s.nextLeftLedgeZ, -1f, finalChance);
        }

        while (s.nextRightLedgeZ < startZ + s.chunkLength)
        {
            float finalChance = Mathf.Clamp01(s.ledgeSpawnChance + ((GetDepthMultiplier(s.nextRightLedgeZ, s) - 1f) * s.obstacleSpawnChanceGrowth));
            if (finalChance <= 0.001f) { s.nextRightLedgeZ = startZ + s.chunkLength + 1f; break; }
            s.nextRightLedgeZ += SpawnSingleLedge(s, startZ, s.nextRightLedgeZ, 1f, finalChance);
        }
    }

    private float SpawnSingleLedge(ProceduralTerrainManager s, float startZ, float globalZ, float side, float finalChance)
    {
        float widthMult = GetWidthMultiplier(globalZ, s);
        float heightMult = GetHeightStretchMultiplier(globalZ, s);
        float sizeMult = GetObstacleSizeMultiplier(globalZ, s);
        
        float width = Random.Range(s.minLedgeWidth, s.maxLedgeWidth) * widthMult * sizeMult;
        float height = Random.Range(s.minLedgeHeight, s.maxLedgeHeight) * heightMult * sizeMult;
        float length = Random.Range(s.minLedgeLength, s.maxLedgeLength) * sizeMult;
        
        if (s.alignToGrid) { width = SnapSizeToGrid(width, s.gridSize); height = SnapSizeToGrid(height, s.gridSize); length = SnapSizeToGrid(length, s.gridSize); }

        float localZ = (globalZ + (length * 0.5f)) - startZ;
        CalculateZones(globalZ + (length * 0.5f), s, out float z1, out float z2, out float z3, out float z4, out float z5, out float z6, out float z7, out float lh, out float mh, out float uh, out float dwh);

        Quaternion rotation = Quaternion.LookRotation(GetRavineDirection(globalZ + (length * 0.5f), s), Vector3.up);
        Vector3 ravineCenterLocal = new Vector3(GetBendOffset(globalZ + (length * 0.5f), s), GetFloorY(globalZ + (length * 0.5f), s), localZ);

        float finalDist = z7 + ((0.5f - Mathf.Clamp01(s.ledgeEmbedRatio)) * width);
        float finalHeightOffset = (lh + mh + uh + dwh) - (height * 0.5f) + (s.ledgeVerticalOffset * heightMult);
        Vector3 localPos = ravineCenterLocal + (rotation * Vector3.up * finalHeightOffset) + (rotation * Vector3.right * (side * finalDist));
        Vector3 globalPos = transform.position + localPos;

        if (s.alignToGrid)
        {
            globalPos.x = SnapPositionToGrid(globalPos.x, width, s.gridSize);
            globalPos.y = SnapPositionToGrid(globalPos.y, height, s.gridSize);
            globalPos.z = SnapPositionToGrid(globalPos.z, length, s.gridSize);
            localPos = globalPos - transform.position;
            rotation = Quaternion.identity;
        }

        GameObject ledge = s.GetObstacle(s.LedgePool, s.ledgeMaterial != null ? s.ledgeMaterial : s.terrainMaterial);
        ledge.transform.SetParent(this.transform);
        activeLedges.Add(ledge);

        ledge.transform.localScale = new Vector3(width, height, length);
        UpdateCubeUVs(ledge, s.baseCubeUVs, s.baseCubeNormals, s.obstacleMaterialTiling); 

        if (s.alignToGrid) { ledge.transform.position = globalPos; ledge.transform.rotation = rotation; }
        else { ledge.transform.localPosition = localPos; ledge.transform.localRotation = rotation; }

        float dynamicGap = length * ((1f - finalChance) / Mathf.Max(finalChance, 0.001f));
        if (s.alignToGrid) dynamicGap = SnapSizeToGrid(dynamicGap, s.gridSize);

        return length + dynamicGap;
    }

    private void UpdateCubeUVs(GameObject cube, Vector2[] baseUVs, Vector3[] baseNormals, float tileScale)
    {
        Mesh mesh = cube.GetComponent<MeshFilter>().mesh;
        Vector2[] scaledUVs = new Vector2[baseUVs.Length];
        Vector3 scale = cube.transform.localScale;

        for (int i = 0; i < baseUVs.Length; i++)
        {
            Vector3 n = baseNormals[i];
            if (Mathf.Abs(n.z) > 0.5f) scaledUVs[i] = new Vector2(baseUVs[i].x * scale.x, baseUVs[i].y * scale.y) * tileScale;
            else if (Mathf.Abs(n.y) > 0.5f) scaledUVs[i] = new Vector2(baseUVs[i].x * scale.x, baseUVs[i].y * scale.z) * tileScale;
            else if (Mathf.Abs(n.x) > 0.5f) scaledUVs[i] = new Vector2(baseUVs[i].x * scale.z, baseUVs[i].y * scale.y) * tileScale;
        }
        mesh.uv = scaledUVs;
    }
}